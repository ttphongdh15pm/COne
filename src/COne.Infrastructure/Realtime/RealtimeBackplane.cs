using Microsoft.Extensions.Configuration;

namespace COne.Infrastructure.Realtime;

/// <summary>
/// The SignalR backplane (CT-080 part 3): with several <c>api</c> replicas, hub messages go through Valkey (an open-source,
/// Redis-compatible server in the stack, ADR-0001) so every replica reaches every client. Off when <c>Realtime:Redis</c>
/// is empty: one replica, in-memory hub.
/// </summary>
public static class RealtimeBackplane
{
    public static bool IsEnabled(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        return !string.IsNullOrWhiteSpace(configuration["Realtime:Redis"]);
    }

    /// <summary>
    /// The StackExchange.Redis configuration, for example <c>cache:6379,password=…,abortConnect=false</c>, or null when off.
    /// The password comes from a secret file. The Api starts even when the server is down and reconnects later.
    /// </summary>
    public static string? ConnectionString(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var server = configuration["Realtime:Redis"];
        if (string.IsNullOrWhiteSpace(server))
        {
            return null;
        }

        // The generated password is alphanumeric, so it cannot break the comma-separated format.
        var parts = new List<string> { server.Trim(), "abortConnect=false" };
        var passwordFile = configuration["Realtime:RedisPasswordFile"];
        if (!string.IsNullOrWhiteSpace(passwordFile) && File.Exists(passwordFile))
        {
            parts.Add($"password={File.ReadAllText(passwordFile).Trim()}");
        }

        return string.Join(',', parts);
    }
}
