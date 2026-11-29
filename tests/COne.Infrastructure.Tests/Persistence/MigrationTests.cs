using COne.Domain.Communities;
using COne.Domain.Posts;
using COne.Domain.Users;
using COne.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace COne.Infrastructure.Tests.Persistence;

/// <summary>Applies every migration to an empty PostgreSQL (Testcontainers; needs Docker or Podman).</summary>
[Trait("Category", "Integration")]
public sealed class MigrationTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 3, 0, 0, TimeSpan.Zero);

    private static readonly string[] CoreTables =
    [
        "users", "communities", "channels", "memberships", "posts", "post_reads", "attachments", "comments", "reactions",
        "folders", "documents", "events", "event_exceptions", "reminders", "rsvps", "notifications", "audit_logs", "invitations", "join_requests",
    ];

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("docker.io/library/postgres:17").Build();

    public async Task InitializeAsync()
    {
        await _database.StartAsync();
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _database.DisposeAsync().AsTask();

    [Fact]
    public async Task Migrations_create_every_core_table_on_an_empty_database()
    {
        await using var context = CreateContext();

        var tables = await context.Database
            .SqlQuery<string>($"SELECT table_name AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public'")
            .ToListAsync();

        foreach (var table in CoreTables)
        {
            tables.ShouldContain(table);
        }

        (await context.Database.GetPendingMigrationsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Model_has_no_changes_without_a_migration()
    {
        await using var context = CreateContext();

        context.Database.HasPendingModelChanges().ShouldBeFalse();
    }

    [Fact]
    public async Task Database_uses_utf8_so_emoji_are_stored_as_typed()
    {
        await using var context = CreateContext();

        var encoding = await context.Database
            .SqlQuery<string>($"SELECT pg_encoding_to_char(encoding) AS \"Value\" FROM pg_database WHERE datname = current_database()")
            .SingleAsync();
        var echoed = await context.Database.SqlQuery<string>($"SELECT {"Hi 😀 👋🏽 👩‍💻 🇻🇳"} AS \"Value\"").SingleAsync();

        encoding.ShouldBe("UTF8");
        echoed.ShouldBe("Hi 😀 👋🏽 👩‍💻 🇻🇳");
    }

    [Fact]
    public async Task No_column_uses_timestamp_without_time_zone()
    {
        await using var context = CreateContext();

        var count = await context.Database
            .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_schema = 'public' AND data_type = 'timestamp without time zone'")
            .SingleAsync();

        count.ShouldBe(0);
    }

    [Fact]
    public async Task Soft_deleted_posts_are_hidden_from_queries()
    {
        Guid postId;
        await using (var context = CreateContext())
        {
            var author = User.Create("sub-" + Guid.NewGuid(), $"{Guid.NewGuid():N}@cone.test", "Author", Now);
            var community = Community.Create("IT department", $"it-{Guid.NewGuid():N}", null, CommunityVisibility.Private, author.Id, Now);
            var channel = Channel.Create(community.Id, Channel.DefaultName, isDefault: true, membersCanPost: false, sortOrder: 0, Now);
            var post = Post.CreateDraft(community.Id, channel.Id, author.Id, "Server maintenance", "Tonight at 22:00", Importance.Important, false, Now);
            post.Publish(Now);

            context.AddRange(author, community, channel, post);
            await context.SaveChangesAsync();

            post.MarkDeleted(Now.AddHours(1));
            await context.SaveChangesAsync();
            postId = post.Id;
        }

        await using (var context = CreateContext())
        {
            (await context.Posts.AnyAsync(p => p.Id == postId)).ShouldBeFalse();
            (await context.Posts.IgnoreQueryFilters().AnyAsync(p => p.Id == postId)).ShouldBeTrue();
        }
    }

    private AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_database.GetConnectionString()).Options);
}
