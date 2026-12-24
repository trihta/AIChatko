using System.Net;
using System.Net.Http.Json;

namespace AIChatko.Tests;

[Trait("Domain", "OwnerLogin")]
public class OwnerHttpTests : IDisposable
{
    private readonly TestApp app = new();
    public void Dispose() => app.Dispose();

    private static object Login(string password, string name = "tilen") => new { name, password };

    [Fact]
    public async Task Cookie_is_protected()
    {
        var response = await app.Anonymous().PostAsJsonAsync("/api/owner/login", Login(TestApp.Password));
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie")).ToLowerInvariant();
        Assert.StartsWith("__host-", cookie);
        foreach (var part in new[] { "secure", "httponly", "samesite=strict", "path=/" }) Assert.Contains(part, cookie);
    }

    [Fact]
    public async Task Wrong_name_and_wrong_password_look_the_same()
    {
        var name = await app.Anonymous().PostAsJsonAsync("/api/owner/login", Login(TestApp.Password, "nobody")).Json(HttpStatusCode.Unauthorized);
        var password = await app.Anonymous().PostAsJsonAsync("/api/owner/login", Login("wrong")).Json(HttpStatusCode.Unauthorized);
        Assert.Equal(name.ToString(), password.ToString());
    }

    [Fact]
    public async Task Sixth_try_is_slowed_only_for_that_address()
    {
        var client = app.Anonymous();
        for (var i = 0; i < 5; i++) await client.PostAsJsonAsync("/api/owner/login", Login("wrong")).Json(HttpStatusCode.Unauthorized);
        var slowed = await client.PostAsJsonAsync("/api/owner/login", Login(TestApp.Password));
        Assert.Equal(HttpStatusCode.TooManyRequests, slowed.StatusCode);
        Assert.Equal(TimeSpan.FromMinutes(1), slowed.Headers.RetryAfter!.Delta);
        var elsewhere = app.Anonymous();
        elsewhere.DefaultRequestHeaders.Add("X-Test-Address", "198.51.100.7");
        await elsewhere.PostAsJsonAsync("/api/owner/login", Login(TestApp.Password)).Json();
        app.Clock.Advance(TimeSpan.FromMinutes(1));
        await client.PostAsJsonAsync("/api/owner/login", Login(TestApp.Password)).Json();
    }

    [Fact]
    public async Task Password_change_ends_other_logins_but_not_this_one()
    {
        HttpClient here = await app.LoggedIn(), other = await app.LoggedIn();
        await here.PostAsJsonAsync("/api/owner/password", new { current = "wrong", @new = "a-new-password" }).Json(HttpStatusCode.Unauthorized);
        await here.PostAsJsonAsync("/api/owner/password", new { current = TestApp.Password, @new = "too-short" }).Json(HttpStatusCode.BadRequest);
        await here.PostAsJsonAsync("/api/owner/password", new { current = TestApp.Password, @new = "a-new-password" }).Json();
        await here.GetAsync("/api/owner/chats").Json();
        await other.GetAsync("/api/owner/chats").Json(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Logout_and_seven_idle_days_end_the_login()
    {
        var client = await app.LoggedIn();
        await client.PostAsync("/api/owner/logout", null).Json();
        await client.GetAsync("/api/owner/chats").Json(HttpStatusCode.Unauthorized);

        client = await app.LoggedIn();
        app.Clock.Advance(TimeSpan.FromDays(6));
        await client.GetAsync("/api/owner/chats").Json();
        app.Clock.Advance(TimeSpan.FromDays(6));
        await client.GetAsync("/api/owner/chats").Json();
        app.Clock.Advance(TimeSpan.FromDays(7) + TimeSpan.FromSeconds(1));
        await client.GetAsync("/api/owner/chats").Json(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://evil.example")]
    [InlineData("http://localhost")]
    [InlineData("null")]
    public async Task Changes_from_another_site_are_refused(string? origin)
    {
        var client = await app.LoggedIn();
        client.DefaultRequestHeaders.Remove("Origin");
        if (origin is not null) client.DefaultRequestHeaders.Add("Origin", origin);
        await client.PostAsJsonAsync("/api/owner/chats", new { title = "x", mode = "shared" }).Json(HttpStatusCode.Forbidden);
        await client.PostAsJsonAsync("/api/owner/login", Login(TestApp.Password)).Json(HttpStatusCode.Forbidden);
        Assert.Equal(0, app.Rows("SELECT count(*) FROM chat"));
    }

    [Fact]
    public async Task Settings_can_be_read_and_changed()
    {
        var client = await app.LoggedIn();
        var settings = await client.GetAsync("/api/owner/settings").Json();
        Assert.Equal(20, settings.GetProperty("pauseAfter").GetInt32());
        await client.PutAsJsonAsync("/api/owner/settings", new { pauseAfter = 5, messageBytes = 2048, sendsPerMinute = 3, inviteDays = 2 }).Json();
        Assert.Equal(5, (await client.GetAsync("/api/owner/settings").Json()).GetProperty("pauseAfter").GetInt32());
        await client.PutAsJsonAsync("/api/owner/settings", new { pauseAfter = 0, messageBytes = 2048, sendsPerMinute = 3, inviteDays = 2 }).Json(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Login_waits_its_turn_while_another_password_is_checked()
    {
        var owner = await app.LoggedIn();
        var throttle = (AIChatko.Owner.LoginThrottle)app.Services.GetService(typeof(AIChatko.Owner.LoginThrottle))!;
        var running = await throttle.StartCheck("attacker", default);
        var login = app.Anonymous().PostAsJsonAsync("/api/owner/login", Login(TestApp.Password));
        await Task.Delay(200);
        Assert.False(login.IsCompleted);
        var second = await app.Anonymous().PostAsJsonAsync("/api/owner/login", Login(TestApp.Password));
        Assert.Equal("login_busy", (await second.Json(HttpStatusCode.TooManyRequests)).Text("error"));
        Assert.NotNull(second.Headers.RetryAfter);
        await owner.GetAsync("/api/owner/chats").Json();
        running!.Dispose();
        await login.Json();
        await app.LoggedIn();
    }

    [Fact]
    public async Task Blocked_address_gets_no_place_in_the_queue()
    {
        var client = app.Anonymous();
        for (var i = 0; i < 5; i++) await client.PostAsJsonAsync("/api/owner/login", Login("wrong")).Json(HttpStatusCode.Unauthorized);
        var throttle = (AIChatko.Owner.LoginThrottle)app.Services.GetService(typeof(AIChatko.Owner.LoginThrottle))!;
        using var running = await throttle.StartCheck("someone else", default);
        var reply = await client.PostAsJsonAsync("/api/owner/login", Login("wrong")).WaitAsync(TimeSpan.FromSeconds(10)).Json(HttpStatusCode.TooManyRequests);
        Assert.Equal("login_slowed", reply.Text("error"));
    }

    [Theory]
    [InlineData(41, 12)]
    [InlineData(5, 257)]
    public async Task Oversized_login_is_refused_before_queueing(int name, int password)
    {
        var throttle = (AIChatko.Owner.LoginThrottle)app.Services.GetService(typeof(AIChatko.Owner.LoginThrottle))!;
        using var running = await throttle.StartCheck("someone else", default);
        await app.Anonymous().PostAsJsonAsync("/api/owner/login", Login(new string('p', password), new string('n', name)))
            .WaitAsync(TimeSpan.FromSeconds(10)).Json(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Password_change_is_slowed_too()
    {
        var client = await app.LoggedIn();
        for (var i = 0; i < 5; i++)
            await client.PostAsJsonAsync("/api/owner/password", new { current = "wrong", @new = "a-new-password" }).Json(HttpStatusCode.Unauthorized);
        await client.PostAsJsonAsync("/api/owner/password", new { current = TestApp.Password, @new = "a-new-password" }).Json(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Copied_cookie_ends_with_logout_and_other_logins_stay()
    {
        async Task<string> NewCookie()
        {
            var response = await app.Anonymous().PostAsJsonAsync("/api/owner/login", Login(TestApp.Password));
            return Assert.Single(response.Headers.GetValues("Set-Cookie")).Split(';')[0];
        }
        HttpClient With(string cookie)
        {
            var client = app.CreateClient(new() { BaseAddress = new Uri(TestApp.Origin), HandleCookies = false });
            client.DefaultRequestHeaders.Add("Origin", TestApp.Origin);
            client.DefaultRequestHeaders.Add("Cookie", cookie);
            return client;
        }
        string phone = await NewCookie(), computer = await NewCookie();
        await With(phone).PostAsync("/api/owner/logout", null).Json();
        await With(phone).GetAsync("/api/owner/chats").Json(HttpStatusCode.Unauthorized);
        await With(computer).GetAsync("/api/owner/chats").Json();
    }
}
