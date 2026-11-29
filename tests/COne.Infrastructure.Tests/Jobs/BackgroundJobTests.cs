using System.Collections.Concurrent;
using COne.Application.Jobs;
using COne.Infrastructure.Jobs;
using COne.Infrastructure.Persistence;
using Hangfire;
using Hangfire.States;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Testcontainers.PostgreSql;

namespace COne.Infrastructure.Tests.Jobs;

/// <summary>Hangfire on a real PostgreSQL (CT-006). Hangfire keeps global state, so all job tests live in this class.</summary>
[Trait("Category", "Integration")]
public sealed class BackgroundJobTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("docker.io/library/postgres:17").Build();
    private readonly CapturingLoggerProvider _logs = new();
    private JobStorage? _storage;

    private JobStorage Storage => _storage ?? throw new InvalidOperationException("Not started.");

    public async Task InitializeAsync()
    {
        await _database.StartAsync();
        await using (var context = CreateContext())
        {
            await context.Database.MigrateAsync();
        }

        var loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(_logs));
        JobsSetup.Configure(GlobalConfiguration.Configuration, _database.GetConnectionString(), loggerFactory);
        _storage = JobStorage.Current;
    }

    public Task DisposeAsync() => _database.DisposeAsync().AsTask();

    private AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_database.GetConnectionString()).Options);

    private BackgroundJobServer StartServer(string name, TimeSpan? schedulePolling = null)
    {
        var options = JobsSetup.ServerOptions(name);
        options.WorkerCount = 4;
        if (schedulePolling is { } polling)
        {
            options.SchedulePollingInterval = polling;
        }

        return new BackgroundJobServer(options, Storage);
    }

    private static async Task WaitUntilAsync(Func<bool> condition, TimeSpan timeout)
    {
        var deadline = TimeProvider.System.GetUtcNow() + timeout;
        while (!condition())
        {
            TimeProvider.System.GetUtcNow().ShouldBeLessThan(deadline, "the job did not run in time");
            await Task.Delay(200);
        }
    }

    [Fact]
    public async Task Two_servers_run_each_job_exactly_once()
    {
        var client = new BackgroundJobClient(Storage);
        var runId = Guid.NewGuid().ToString("N");
        using (StartServer("first"))
        using (StartServer("second"))
        {
            for (var i = 0; i < 40; i++)
            {
                client.Enqueue<CountingJob>(job => job.RunAsync(runId, i));
            }

            await WaitUntilAsync(() => CountingJob.Total(runId) >= 40, TimeSpan.FromSeconds(60));
            await Task.Delay(TimeSpan.FromSeconds(3));
        }

        CountingJob.Total(runId).ShouldBe(40);
        CountingJob.Runs.Where(r => r.Key.StartsWith(runId, StringComparison.Ordinal)).ShouldAllBe(r => r.Value == 1);
    }

    [Fact]
    public async Task Scheduled_job_runs_at_its_time()
    {
        var client = new BackgroundJobClient(Storage);
        var runId = Guid.NewGuid().ToString("N");
        var at = TimeProvider.System.GetUtcNow().AddSeconds(4);
        using (StartServer("scheduler", schedulePolling: TimeSpan.FromSeconds(1)))
        {
            client.Schedule<TimedJob>(job => job.RunAsync(runId), at);
            await WaitUntilAsync(() => TimedJob.RanAt.ContainsKey(runId), TimeSpan.FromSeconds(60));
        }

        var ranAt = TimedJob.RanAt[runId];
        ranAt.ShouldBeGreaterThanOrEqualTo(at.AddSeconds(-1));
        ranAt.ShouldBeLessThan(at.AddSeconds(30));
    }

    [Fact]
    public void Scheduler_checks_well_inside_a_minute()
    {
        JobsSetup.SchedulePollingInterval.ShouldBeLessThanOrEqualTo(TimeSpan.FromSeconds(30));
        JobsSetup.ServerOptions("x").SchedulePollingInterval.ShouldBe(JobsSetup.SchedulePollingInterval);
    }

    [Fact]
    public void Every_job_retries_three_times_after_1_5_and_15_minutes_then_fails()
    {
        var retry = GlobalJobFilters.Filters.Select(f => f.Instance).OfType<AutomaticRetryAttribute>().ShouldHaveSingleItem();

        retry.Attempts.ShouldBe(3);
        retry.DelaysInSeconds.ShouldBe([60, 300, 900]);
        retry.OnAttemptsExceeded.ShouldBe(AttemptsExceededAction.Fail);
    }

    [Fact]
    public async Task A_job_that_fails_for_good_raises_an_alert()
    {
        var client = new BackgroundJobClient(Storage);
        string jobId;
        using (StartServer("failures"))
        {
            jobId = client.Enqueue<FailingJob>(job => job.RunAsync());
            await WaitUntilAsync(() => _logs.Errors.Any(e => e.Contains(jobId, StringComparison.Ordinal)), TimeSpan.FromSeconds(60));
        }

        Storage.GetMonitoringApi().JobDetails(jobId).History[0].StateName.ShouldBe(FailedState.StateName);
        _logs.Errors.ShouldContain(e => e.Contains("FailingJob.RunAsync", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RunOnceAsync_does_the_work_once_per_key()
    {
        await using var context = CreateContext();
        var store = new IdempotencyStore(context, TimeProvider.System);
        var key = $"notification:{Guid.NewGuid():N}:user:email";
        var sent = 0;

        var first = await store.RunOnceAsync(key, _ => Task.FromResult(++sent), CancellationToken.None);
        var second = await store.RunOnceAsync(key, _ => Task.FromResult(++sent), CancellationToken.None);

        first.ShouldBeTrue();
        second.ShouldBeFalse();
        sent.ShouldBe(1);
    }

    [Fact]
    public async Task RunOnceAsync_releases_the_key_when_the_work_fails()
    {
        await using var context = CreateContext();
        var store = new IdempotencyStore(context, TimeProvider.System);
        var key = $"notification:{Guid.NewGuid():N}";

        await Should.ThrowAsync<InvalidOperationException>(() =>
            store.RunOnceAsync(key, _ => throw new InvalidOperationException("SMTP down"), CancellationToken.None));
        var retried = await store.RunOnceAsync(key, _ => Task.CompletedTask, CancellationToken.None);

        retried.ShouldBeTrue();
    }

    [Fact]
    public async Task Old_keys_are_cleaned_up()
    {
        await using var context = CreateContext();
        var past = new FixedTime(TimeProvider.System.GetUtcNow().AddDays(-40));
        var oldKey = $"old:{Guid.NewGuid():N}";
        var newKey = $"new:{Guid.NewGuid():N}";
        await new IdempotencyStore(context, past).TryClaimAsync(oldKey, CancellationToken.None);
        var store = new IdempotencyStore(context, TimeProvider.System);
        await store.TryClaimAsync(newKey, CancellationToken.None);

        var removed = await new CleanupJobKeysJob(store).RunAsync(CancellationToken.None);

        removed.ShouldBeGreaterThanOrEqualTo(1);
        (await store.TryClaimAsync(oldKey, CancellationToken.None)).ShouldBeTrue();
        (await store.TryClaimAsync(newKey, CancellationToken.None)).ShouldBeFalse();
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

public sealed class CountingJob
{
    public static ConcurrentDictionary<string, int> Runs { get; } = new();

    public static int Total(string runId) => Runs.Where(r => r.Key.StartsWith(runId, StringComparison.Ordinal)).Sum(r => r.Value);

    public Task RunAsync(string runId, int number)
    {
        Runs.AddOrUpdate($"{runId}:{number}", 1, (_, count) => count + 1);
        return Task.CompletedTask;
    }
}

public sealed class TimedJob
{
    public static ConcurrentDictionary<string, DateTimeOffset> RanAt { get; } = new();

    public Task RunAsync(string runId)
    {
        RanAt[runId] = TimeProvider.System.GetUtcNow();
        return Task.CompletedTask;
    }
}

public sealed class FailingJob
{
    [AutomaticRetry(Attempts = 0, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public Task RunAsync() => throw new InvalidOperationException("Planned failure for the test");
}

internal sealed class CapturingLoggerProvider : ILoggerProvider
{
    public ConcurrentQueue<string> Messages { get; } = new();

    public IEnumerable<string> Errors => Messages.Where(m => m.StartsWith("Error:", StringComparison.Ordinal));

    public ILogger CreateLogger(string categoryName) => new Logger(this);

    public void Dispose()
    {
    }

    private sealed class Logger(CapturingLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            provider.Messages.Enqueue($"{logLevel}: {formatter(state, exception)}");
    }
}
