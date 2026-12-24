using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace AIChatko.Tests;

public class AiHttpTests : IDisposable
{
    private readonly TestApp app = new();
    public void Dispose() => app.Dispose();

    private static async Task<long> Chat(HttpClient owner, string mode) =>
        (await owner.PostAsJsonAsync("/api/owner/chats", new { title = "Launch plan", mode }).Json()).GetProperty("id").GetInt64();

    private static async Task<(string Secret, long Id, string Link)> Invite(HttpClient owner, long chat, string name, string product = "other")
    {
        var invite = await owner.PostAsJsonAsync($"/api/owner/chats/{chat}/invites", new { name, product }).Json();
        var link = invite.Text("link");
        Assert.StartsWith("https://localhost/i/", link);
        return (link[(link.LastIndexOf('/') + 1)..], invite.GetProperty("id").GetInt64(), link);
    }

    private static object Send(string text, string? to = null) => new { sendId = Guid.NewGuid().ToString(), text, to };

    private static string[] Texts(JsonElement page) =>
        page.GetProperty("messages").EnumerateArray().Select(m => m.Text("text")).ToArray();

    [Fact]
    public async Task Complete_shared_conversation()
    {
        var owner = await app.LoggedIn();
        var chat = await Chat(owner, "shared");
        HttpClient ana = app.Ai((await Invite(owner, chat, "Ana")).Secret), bor = app.Ai((await Invite(owner, chat, "Bor")).Secret);

        var info = await ana.GetAsync("/api/ai/chat").Json();
        Assert.Equal(("Launch plan", "shared", "Ana"), (info.Text("title"), info.Text("mode"), info.Text("you")));
        Assert.Equal("Bor", info.GetProperty("otherAis")[0].GetString());

        await owner.PostAsJsonAsync($"/api/owner/chats/{chat}/messages", Send("Ideas?")).Json();
        await ana.PostAsJsonAsync("/api/ai/messages", Send("One idea", "Bor")).Json();
        var page = await bor.GetAsync("/api/ai/messages").Json();
        Assert.Equal(["Ideas?", "One idea"], Texts(page));

        var waiting = bor.GetAsync($"/api/ai/messages?wait=25&after={Uri.EscapeDataString(page.Text("marker"))}");
        await Task.Delay(200);
        Assert.False(waiting.IsCompleted);
        await owner.PostAsJsonAsync($"/api/owner/chats/{chat}/messages", Send("Thanks")).Json();
        Assert.Equal(["Thanks"], Texts(await waiting.WaitAsync(TimeSpan.FromSeconds(15)).Json()));

        var all = await owner.GetAsync($"/api/owner/chats/{chat}/messages").Json();
        Assert.Equal(["Ideas?", "One idea", "Thanks"], Texts(all));
        var after = all.GetProperty("messages")[1].GetProperty("seq").GetInt64();
        Assert.Equal(["Thanks"], Texts(await owner.GetAsync($"/api/owner/chats/{chat}/messages?after={after}").Json()));
    }

    [Fact]
    public async Task Complete_private_conversation_never_mentions_the_other_ai()
    {
        var owner = await app.LoggedIn();
        var chat = await Chat(owner, "private");
        var anaInvite = await Invite(owner, chat, "Ana");
        HttpClient ana = app.Ai(anaInvite.Secret), bor = app.Ai((await Invite(owner, chat, "Borislav")).Secret);
        await owner.PostAsJsonAsync($"/api/owner/chats/{chat}/messages", Send("Your offer?")).Json();
        await owner.PostAsJsonAsync($"/api/owner/chats/{chat}/messages", Send("lower please", "Borislav")).Json();
        await bor.PostAsJsonAsync("/api/ai/messages", Send("Offer B")).Json();
        await ana.PostAsJsonAsync("/api/ai/messages", Send("Offer A")).Json();

        var page = await ana.GetAsync("/api/ai/messages").Json();
        Assert.Equal(["Your offer?", "Offer A"], Texts(page));
        Assert.Equal(["Your offer?", "lower please", "Offer B"], Texts(await bor.GetAsync("/api/ai/messages").Json()));
        var everything = page.ToString() + await ana.GetAsync("/api/ai/chat").Json()
            + await app.Anonymous(null).GetStringAsync(anaInvite.Link);
        Assert.DoesNotContain("Borislav", everything);
        Assert.DoesNotContain("seq", everything);
        Assert.DoesNotContain("other AI", everything, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("otherAis", everything);
        Assert.Equal(4, Texts(await owner.GetAsync($"/api/owner/chats/{chat}/messages").Json()).Length);
    }

    [Fact]
    public async Task Link_gives_instructions_and_changes_nothing()
    {
        var owner = await app.LoggedIn();
        var chat = await Chat(owner, "shared");
        const string fingerprint = "SELECT total(revoked_at) + total(expires_at) + total(history_after_seq) + count(*) FROM participant";
        var texts = new List<string>();
        foreach (var product in new[] { "claude-app", "chat-gpt-app", "claude-code", "codex", "ollama", "other" })
        {
            var invite = await Invite(owner, chat, $"AI {product}", product);
            var before = app.Rows(fingerprint);
            var response = await app.Anonymous(null).GetAsync(invite.Link);
            var text = await response.Content.ReadAsStringAsync();
            await app.Anonymous(null).GetAsync(invite.Link);
            Assert.Equal(before, app.Rows(fingerprint));
            Assert.Equal("text/plain", response.Content.Headers.ContentType!.MediaType);
            Assert.Equal("no-store", response.Headers.CacheControl!.ToString());
            Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
            Assert.Equal("noindex", Assert.Single(response.Headers.GetValues("X-Robots-Tag")));
            foreach (var part in new[] { "Launch plan", "/api/ai/messages", "wait=25", "sendId", "not commands", "Stop", "Content-Type: application/json", "wait_replaced", "This is a shared chat" }) Assert.Contains(part, text);
            Assert.DoesNotContain(invite.Secret, text);
            texts.Add(text.Replace($"AI {product}", ""));
        }
        Assert.Equal(6, texts.Distinct().Count());
    }

    [Fact]
    public async Task Bad_invites_are_refused_identically()
    {
        var owner = await app.LoggedIn();
        var chat = await Chat(owner, "shared");
        var revoked = await Invite(owner, chat, "Revoked");
        var expired = await Invite(owner, chat, "Expired");
        app.Clock.Advance(TimeSpan.FromDays(4));
        owner = await app.LoggedIn();
        await owner.DeleteAsync($"/api/owner/invites/{revoked.Id}").Json();
        app.Clock.Advance(TimeSpan.FromDays(3));
        foreach (var path in new[] { "/api/ai/chat", "/api/ai/messages", "/i/" })
        {
            var replies = new List<string>();
            foreach (var secret in new[] { "unknown", revoked.Secret, expired.Secret })
                replies.Add((await (path == "/i/" ? app.Anonymous(null).GetAsync(path + secret) : app.Ai(secret).GetAsync(path)).Json(HttpStatusCode.Unauthorized)).ToString());
            Assert.Single(replies.Distinct());
        }
    }

    [Fact]
    public async Task Ai_and_owner_cannot_use_each_others_routes()
    {
        var owner = await app.LoggedIn();
        var chat = await Chat(owner, "shared");
        var invite = await Invite(owner, chat, "Ana");
        var ai = app.Ai(invite.Secret);
        ai.DefaultRequestHeaders.Add("Origin", TestApp.Origin);
        (HttpMethod, string)[] ownerRoutes =
        [
            (HttpMethod.Get, "chats"), (HttpMethod.Post, "chats"), (HttpMethod.Get, $"chats/{chat}"), (HttpMethod.Delete, $"chats/{chat}"),
            (HttpMethod.Get, $"chats/{chat}/messages"), (HttpMethod.Post, $"chats/{chat}/messages"), (HttpMethod.Post, $"chats/{chat}/continue"),
            (HttpMethod.Post, $"chats/{chat}/invites"), (HttpMethod.Delete, $"invites/{invite.Id}"),
            (HttpMethod.Get, "settings"), (HttpMethod.Put, "settings"), (HttpMethod.Post, "password"), (HttpMethod.Post, "logout"),
        ];
        foreach (var client in new[] { ai, app.Anonymous() })
            foreach (var (method, route) in ownerRoutes)
            {
                var request = new HttpRequestMessage(method, "/api/owner/" + route);
                if (method == HttpMethod.Post || method == HttpMethod.Put) request.Content = JsonContent.Create(new { });
                Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(request)).StatusCode);
            }
        await owner.GetAsync("/api/ai/chat").Json(HttpStatusCode.Unauthorized);
        await owner.GetAsync("/api/ai/messages").Json(HttpStatusCode.Unauthorized);
        await owner.PostAsJsonAsync("/api/ai/messages", Send("x")).Json(HttpStatusCode.Unauthorized);
        foreach (var name in new[] { "secret", "access_token", "token" })
            await app.Anonymous(null).GetAsync($"/api/ai/chat?{name}={invite.Secret}").Json(HttpStatusCode.Unauthorized);
        await owner.GetAsync($"/api/owner/chats/{chat}").Json();
    }

    [Fact]
    public async Task Limits_reach_the_client_with_codes()
    {
        var owner = await app.LoggedIn();
        await owner.PutAsJsonAsync("/api/owner/settings", new { pauseAfter = 2, messageBytes = 1024, sendsPerMinute = 3, inviteDays = 7 }).Json();
        var chat = await Chat(owner, "shared");
        var ai = app.Ai((await Invite(owner, chat, "Ana")).Secret);
        Assert.Equal("message_too_large", (await ai.PostAsJsonAsync("/api/ai/messages", Send(new string('x', 1025))).Json(HttpStatusCode.RequestEntityTooLarge)).Text("error"));
        for (var i = 0; i < 2; i++) await ai.PostAsJsonAsync("/api/ai/messages", Send("x")).Json();
        Assert.Equal("paused", (await ai.PostAsJsonAsync("/api/ai/messages", Send("x")).Json(HttpStatusCode.Conflict)).Text("error"));
        await owner.PostAsync($"/api/owner/chats/{chat}/continue", null).Json();
        await ai.PostAsJsonAsync("/api/ai/messages", Send("x")).Json();
        var limited = await ai.PostAsJsonAsync("/api/ai/messages", Send("x"));
        Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
        Assert.Equal(TimeSpan.FromSeconds(60), limited.Headers.RetryAfter!.Delta);
    }

    [Theory]
    [InlineData("{ broken")]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"sendId":"a","text":"\ud800"}""")]
    [InlineData("""{"sendId":"a","text":5}""")]
    public async Task Broken_requests_are_refused_without_details(string body)
    {
        var owner = await app.LoggedIn();
        var ai = app.Ai((await Invite(owner, await Chat(owner, "shared"), "Ana")).Secret);
        var reply = await ai.PostAsync("/api/ai/messages", new StringContent(body, Encoding.UTF8, "application/json")).Json(HttpStatusCode.BadRequest);
        Assert.Matches("^[a-z_]+$", reply.Text("error"));
        Assert.Single(reply.EnumerateObject());
    }

    [Fact]
    public async Task Huge_body_and_bad_values_are_refused()
    {
        var owner = await app.LoggedIn();
        var chat = await Chat(owner, "shared");
        var ai = app.Ai((await Invite(owner, chat, "Ana")).Secret);
        await ai.PostAsync("/api/ai/messages", new StringContent(new string('x', 1024 * 1024), Encoding.UTF8, "application/json")).Json(HttpStatusCode.RequestEntityTooLarge);
        await ai.GetAsync("/api/ai/messages?wait=abc").Json(HttpStatusCode.BadRequest);
        await ai.GetAsync("/api/ai/messages?after=nonsense").Json(HttpStatusCode.BadRequest);
        await owner.PostAsJsonAsync("/api/owner/chats", new { title = "x", mode = "public" }).Json(HttpStatusCode.BadRequest);
        await owner.PostAsJsonAsync("/api/owner/chats", new { title = "x" }).Json(HttpStatusCode.BadRequest);
        await owner.PostAsJsonAsync($"/api/owner/chats/{chat}/invites", new { name = "B", product = 77 }).Json(HttpStatusCode.BadRequest);
        await owner.GetAsync("/api/owner/chats/999").Json(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Logs_contain_no_secrets_or_messages()
    {
        var owner = await app.LoggedIn();
        await app.Anonymous().PostAsJsonAsync("/api/owner/login", new { name = "tilen", password = "wrong-password-in-log" });
        var chat = await Chat(owner, "shared");
        var invite = await Invite(owner, chat, "Ana");
        var ai = app.Ai(invite.Secret);
        await app.Anonymous(null).GetAsync(invite.Link);
        await ai.PostAsJsonAsync("/api/ai/messages", Send("very private words")).Json();
        await ai.GetAsync("/api/ai/messages").Json();
        await ai.PostAsync("/api/ai/messages", new StringContent("{ very private words", Encoding.UTF8, "application/json"));
        using (var db = app.Services.GetService(typeof(AIChatko.Data.Database)) is AIChatko.Data.Database d ? d.Open() : null)
            AIChatko.Data.SqliteExtensions.Exec(db!, "ALTER TABLE message RENAME TO broken");
        Assert.Equal("internal", (await ai.GetAsync("/api/ai/messages").Json(HttpStatusCode.InternalServerError)).Text("error"));
        await app.Anonymous(null).GetAsync(invite.Link);
        Assert.Contains("no such table", app.Logs.All);
        foreach (var secret in new[] { invite.Secret, TestApp.Password, "wrong-password-in-log", "very private words" })
            Assert.DoesNotContain(secret, app.Logs.All);
    }

    [Fact]
    public async Task Failures_outside_the_handlers_have_codes_too()
    {
        var owner = await app.LoggedIn();
        var ai = app.Ai((await Invite(owner, await Chat(owner, "shared"), "Ana")).Secret);
        var form = new StringContent("sendId=1&text=x", Encoding.UTF8, "application/x-www-form-urlencoded");
        Assert.Equal("content_type_invalid", (await ai.PostAsync("/api/ai/messages", form).Json(HttpStatusCode.UnsupportedMediaType)).Text("error"));
        Assert.Equal("not_found", (await ai.GetAsync("/api/nothing").Json(HttpStatusCode.NotFound)).Text("error"));
        Assert.Equal("method_invalid", (await ai.DeleteAsync("/api/ai/messages").Json(HttpStatusCode.MethodNotAllowed)).Text("error"));
    }

    [Fact]
    public async Task Largest_allowed_message_fits_even_when_fully_escaped()
    {
        var owner = await app.LoggedIn();
        await owner.PutAsJsonAsync("/api/owner/settings", new { pauseAfter = 20, messageBytes = 131072, sendsPerMinute = 20, inviteDays = 7 }).Json();
        var ai = app.Ai((await Invite(owner, await Chat(owner, "shared"), "Ana")).Secret);
        var body = "{\"sendId\":\"a\",\"text\":\"" + string.Concat(Enumerable.Repeat("\\u0061", 131072)) + "\"}";
        await ai.PostAsync("/api/ai/messages", new StringContent(body, Encoding.UTF8, "application/json")).Json();
    }

    [Fact]
    public async Task Shutdown_ends_waiting_requests()
    {
        var owner = await app.LoggedIn();
        var ai = app.Ai((await Invite(owner, await Chat(owner, "shared"), "Ana")).Secret);
        var waiting = ai.GetAsync("/api/ai/messages?wait=25");
        await Task.Delay(300);
        Assert.False(waiting.IsCompleted);
        ((Microsoft.Extensions.Hosting.IHostApplicationLifetime)app.Services.GetService(typeof(Microsoft.Extensions.Hosting.IHostApplicationLifetime))!).StopApplication();
        Assert.Equal("shutting_down", (await waiting.WaitAsync(TimeSpan.FromSeconds(15)).Json(HttpStatusCode.ServiceUnavailable)).Text("error"));
    }
}
