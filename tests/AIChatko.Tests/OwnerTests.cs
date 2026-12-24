using AIChatko.Owner;

namespace AIChatko.Tests;

public class OwnerTests : IDisposable
{
    private readonly TestBed bed = new();
    public void Dispose() => bed.Dispose();

    private (int? Exit, string Output) Run(string stdin, params string[] args)
    {
        var output = new StringWriter();
        return (Commands.TryRun(args, new StringReader(stdin), output, () => bed.Db), output.ToString());
    }

    [Fact]
    public void Owner_is_created_once_with_a_long_enough_password()
    {
        Assert.Equal(1, Run("elevenchars\n", "create-owner", "tilen").Exit);
        Assert.Equal(0, Run("twelve-chars\n", "create-owner", "tilen").Exit);
        Assert.Equal(1, Run("another-password\n", "create-owner", "mallory").Exit);
        var account = new OwnerAccount(bed.Db);
        Assert.NotNull(account.Verify("tilen", "twelve-chars"));
        Assert.NotNull(account.Verify("TILEN", "twelve-chars"));
        Assert.Null(account.Verify("tilen", "wrong-password"));
        Assert.Null(account.Verify("mallory", "twelve-chars"));
    }

    [Fact]
    public void Password_is_never_taken_from_arguments_or_printed()
    {
        Assert.Equal(1, Run("", "create-owner", "tilen", "password-in-args").Exit);
        Assert.DoesNotContain("twelve-chars", Run("twelve-chars\n", "create-owner", "tilen").Output);
    }

    [Fact]
    public void Reset_replaces_password_and_ends_sessions()
    {
        Assert.Equal(1, Run("new-password-1\n", "reset-password").Exit);
        Run("twelve-chars\n", "create-owner", "tilen");
        var account = new OwnerAccount(bed.Db);
        var stamp = account.Verify("tilen", "twelve-chars")!;
        Assert.True(account.IsCurrent(stamp));
        Assert.Equal(0, Run("new-password-1\n", "reset-password").Exit);
        Assert.False(account.IsCurrent(stamp));
        Assert.Null(account.Verify("tilen", "twelve-chars"));
        Assert.NotNull(account.Verify("tilen", "new-password-1"));
    }

    [Fact]
    public void Sixth_try_waits_one_minute_then_doubles_to_fifteen()
    {
        var throttle = new LoginThrottle(bed.Clock);
        for (var i = 0; i < 5; i++) Assert.Null(throttle.TryBegin("1.1.1.1"));
        foreach (var minutes in new[] { 1, 2, 4, 8, 15, 15 })
        {
            Assert.Equal(TimeSpan.FromMinutes(minutes), throttle.TryBegin("1.1.1.1"));
            bed.Clock.Advance(TimeSpan.FromMinutes(minutes));
            Assert.Null(throttle.TryBegin("1.1.1.1"));
        }
        Assert.Null(throttle.TryBegin("2.2.2.2"));
    }

    [Fact]
    public void Success_clears_the_count()
    {
        var throttle = new LoginThrottle(bed.Clock);
        for (var i = 0; i < 4; i++) throttle.TryBegin("a");
        throttle.Succeeded("a");
        for (var i = 0; i < 5; i++) Assert.Null(throttle.TryBegin("a"));
    }

    [Fact]
    public void Addresses_in_one_ipv6_network_count_together()
    {
        static string Key(string ip) => LoginThrottle.Key(System.Net.IPAddress.Parse(ip));
        Assert.Equal(Key("2001:db8:1:2::1"), Key("2001:db8:1:2:ffff::9"));
        Assert.NotEqual(Key("2001:db8:1:2::1"), Key("2001:db8:1:3::1"));
        Assert.Equal(Key("10.0.0.1"), Key("::ffff:10.0.0.1"));
        Assert.NotEqual(Key("10.0.0.1"), Key("10.0.0.2"));
    }

    [Fact]
    public void Address_table_cannot_grow_without_limit()
    {
        var throttle = new LoginThrottle(bed.Clock);
        for (var i = 0; i < LoginThrottle.MaxAddresses + 500; i++) throttle.TryBegin($"a{i}");
        Assert.Equal(LoginThrottle.MaxAddresses, throttle.Count);
    }

    [Fact]
    public void Wrong_name_takes_about_as_long_as_a_wrong_password()
    {
        var account = new OwnerAccount(bed.Db);
        account.Create("tilen", "twelve-chars");
        account.Verify("nobody", "wrong-password");
        double Time(string name) => Enumerable.Range(0, 5).Min(_ =>
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            account.Verify(name, "wrong-password");
            return watch.Elapsed.TotalMilliseconds;
        });
        Assert.True(Time("nobody") > Time("tilen") / 4);
    }
}
