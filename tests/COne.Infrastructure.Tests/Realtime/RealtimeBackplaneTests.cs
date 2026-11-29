using COne.Infrastructure.Realtime;
using Microsoft.Extensions.Configuration;

namespace COne.Infrastructure.Tests.Realtime;

public sealed class RealtimeBackplaneTests
{
    private static IConfiguration Config(params (string Key, string? Value)[] values) => new FlatConfiguration(values.ToDictionary(v => v.Key, v => v.Value));

    [Fact]
    public void ConnectionString_is_null_without_a_server()
    {
        var configuration = Config(("Realtime:Redis", " "));

        RealtimeBackplane.IsEnabled(configuration).ShouldBeFalse();
        RealtimeBackplane.ConnectionString(configuration).ShouldBeNull();
    }

    [Fact]
    public void ConnectionString_reads_the_password_from_the_secret_file_and_never_blocks_startup()
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "s3cret\n");

            var connection = RealtimeBackplane.ConnectionString(Config(("Realtime:Redis", "cache:6379"), ("Realtime:RedisPasswordFile", file)));

            connection.ShouldBe("cache:6379,abortConnect=false,password=s3cret");
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void ConnectionString_fails_when_the_password_file_is_missing()
    {
        var configuration = Config(("Realtime:Redis", "cache:6379"), ("Realtime:RedisPasswordFile", "/no/such/file"));

        Should.Throw<InvalidOperationException>(() => RealtimeBackplane.ConnectionString(configuration));
    }

    /// <summary>Only the indexer is used; the configuration package itself is not referenced by this project.</summary>
    private sealed class FlatConfiguration(Dictionary<string, string?> values) : IConfiguration
    {
        public string? this[string key]
        {
            get => values.GetValueOrDefault(key);
            set => values[key] = value;
        }

        public IEnumerable<IConfigurationSection> GetChildren() => [];

        public Microsoft.Extensions.Primitives.IChangeToken GetReloadToken() => throw new NotSupportedException();

        public IConfigurationSection GetSection(string key) => throw new NotSupportedException();
    }
}
