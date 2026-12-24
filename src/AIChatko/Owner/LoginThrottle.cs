using System.Net;
using System.Net.Sockets;

namespace AIChatko.Owner;

/// <summary>Slows password guessing per network address, so a stranger cannot lock the owner out.</summary>
public sealed class LoginThrottle(TimeProvider clock)
{
    public const int MaxAddresses = 10_000;
    public const int MaxQueue = 200;
    private static readonly TimeSpan MaxQueueTime = TimeSpan.FromSeconds(20);
    private const int FreeTries = 5;
    private static readonly TimeSpan MaxDelay = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan Forget = TimeSpan.FromHours(1);

    private sealed record Entry(int Tries, DateTimeOffset BlockedUntil, DateTimeOffset LastTry);

    private readonly Lock gate = new();
    private readonly Dictionary<string, Entry> entries = [];
    private readonly HashSet<string> queue = [];
    private readonly SemaphoreSlim checking = new(1);
    private DateTimeOffset lastCleanup;

    public int Count { get { lock (gate) return entries.Count; } }

    /// <summary>
    /// Password checks are slow on purpose. Only one runs at a time, so a flood of tries cannot take the server away
    /// from people who are already logged in. Others queue in order, with one place per address, so the owner still
    /// gets a turn. Returns null when this address is already queued, the queue is full or the turn takes too long.
    /// </summary>
    public async Task<IDisposable?> StartCheck(string address, CancellationToken ct)
    {
        lock (gate)
            if (queue.Count >= MaxQueue || !queue.Add(address)) return null;
        var started = false;
        try
        {
            started = await checking.WaitAsync(MaxQueueTime, ct);
            return started ? new Check(this, address) : null;
        }
        finally
        {
            if (!started) Leave(address);
        }
    }

    private void Leave(string address)
    {
        lock (gate) queue.Remove(address);
    }

    private sealed class Check(LoginThrottle throttle, string address) : IDisposable
    {
        public void Dispose()
        {
            throttle.Leave(address);
            throttle.checking.Release();
        }
    }

    /// <summary>The remaining wait of an address that has to slow down, without counting a try.</summary>
    public TimeSpan? Blocked(string address)
    {
        lock (gate)
        {
            var left = (entries.GetValueOrDefault(address)?.BlockedUntil ?? default) - clock.GetUtcNow();
            return left > TimeSpan.Zero ? left : null;
        }
    }

    /// <summary>Counts a try before the password is checked, so parallel guesses count too. Returns the wait if refused.</summary>
    public TimeSpan? TryBegin(string address)
    {
        lock (gate)
        {
            var now = clock.GetUtcNow();
            if (now - lastCleanup > TimeSpan.FromMinutes(1))
            {
                lastCleanup = now;
                foreach (var old in entries.Where(e => now - e.Value.LastTry > Forget).Select(e => e.Key).ToList()) entries.Remove(old);
            }

            var entry = entries.GetValueOrDefault(address) ?? new Entry(0, now, now);
            if (entry.BlockedUntil > now) return entry.BlockedUntil - now;

            if (entries.Count >= MaxAddresses && !entries.ContainsKey(address)) entries.Remove(entries.MinBy(e => e.Value.LastTry).Key);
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
