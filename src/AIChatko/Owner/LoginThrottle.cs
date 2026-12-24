using System.Net;
using System.Net.Sockets;

namespace AIChatko.Owner;

/// <summary>Slows password guessing per network address, so a stranger cannot lock the owner out.</summary>
public sealed class LoginThrottle(TimeProvider clock)
{
    private const int FreeTries = 5;
    private static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Forget = TimeSpan.FromHours(1);

    private sealed record Entry(int Tries, DateTimeOffset BlockedUntil, DateTimeOffset LastTry);

    private readonly Lock gate = new();
    private readonly Dictionary<string, Entry> entries = [];

    /// <summary>Counts a try before the password is checked, so parallel guesses count too. Returns the wait if refused.</summary>
    public TimeSpan? TryBegin(string address)
    {
        lock (gate)
        {
            var now = clock.GetUtcNow();
            foreach (var old in entries.Where(e => now - e.Value.LastTry > Forget).Select(e => e.Key).ToList()) entries.Remove(old);

            var entry = entries.GetValueOrDefault(address) ?? new Entry(0, now, now);
            if (entry.BlockedUntil > now) return entry.BlockedUntil - now;

            var tries = entry.Tries + 1;
            var delay = tries < FreeTries ? TimeSpan.Zero : TimeSpan.FromMinutes(Math.Pow(2, Math.Min(tries - FreeTries, 10)));
            entries[address] = new Entry(tries, now + (delay < MaxDelay ? delay : MaxDelay), now);
            return null;
        }
    }

    public void Succeeded(string address)
    {
        lock (gate) entries.Remove(address);
    }

    /// <summary>One IPv6 customer usually has a whole /64 network, so it counts as one address.</summary>
    public static string Key(IPAddress? address)
    {
        if (address is null) return "unknown";
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8))
            : address.ToString();
    }
}
