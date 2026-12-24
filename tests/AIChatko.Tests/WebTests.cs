using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AIChatko.Chat;
using Microsoft.Extensions.DependencyInjection;

namespace AIChatko.Tests;

[Trait("Domain", "Web")]
public class WebTests : IDisposable
{
    private readonly TestApp app = new();
    public void Dispose() => app.Dispose();
    private const string Chats = "/api/owner/chats";
    private const string Messages = "/api/ai/messages";
    private static object Send(string text, string? to = null) => new { sendId = Guid.NewGuid().ToString(), text, to };
    private static async Task<string> Create(HttpClient owner, string mode = "private") =>
        Chats + "/" + (await owner.PostAsJsonAsync(Chats, new { title = "Design", mode }).Json()).GetProperty("id").GetInt64();

    private async Task<(HttpClient Client, long Id, string Secret)> Invite(HttpClient owner, string path, string name = "Atlas")
    {
        var invite = await owner.PostAsJsonAsync(path + "/invites", new { name, seeHistory = false }).Json();
        var secret = invite.Text("link").Split('/').Last();
        return (app.Ai(secret), invite.GetProperty("id").GetInt64(), secret);
    }

    [Fact]
    public async Task Long_visible_history_estimate_fits_owner_request_timeout()
    {
        var owner = await app.LoggedIn();
        var path = await Create(owner);
        await Invite(owner, path);
        var id = long.Parse(path.Split('/').Last(), System.Globalization.CultureInfo.InvariantCulture);
        // Seed an existing 40 MB history in one transaction. Include a NUL in every tenth message.
        using (var db = app.Services.GetRequiredService<AIChatko.Data.Database>().Open())
        using (var command = db.CreateCommand())
        {
            command.CommandText = """
                WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i+1 FROM n WHERE i<10000)
                INSERT INTO message(id, chat_id, to_owner, text, send_id, sent_at)
                SELECT lower(hex(randomblob(16))), $chat, 0,
                    CASE WHEN i%10=0 THEN char(0)||substr($body,2) ELSE $body END, 'seed-'||i, i FROM n
                """;
            command.Parameters.AddWithValue("$chat", id);
            command.Parameters.AddWithValue("$body", new string('x', 4000));
            command.ExecuteNonQuery();
        }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var details = await owner.GetAsync(path).Json();
        watch.Stop();
        Assert.Equal(10_000_000, details.GetProperty("participants")[0].GetProperty("estimatedTokens").GetInt32());
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(15), $"Owner read took {watch.Elapsed}");
    }

    [Fact]
    public async Task Estimates_include_embedded_zeros_and_unicode_only_in_visible_history()
    {
        var owner = await app.LoggedIn();
        var path = await Create(owner);
        await owner.PostAsJsonAsync(path + "/messages", Send("excluded\0history")).Json();
        var a = await Invite(owner, path);
        var b = await Invite(owner, path, "Birch");
        async Task<int> Estimate() => (await owner.GetAsync(path).Json())
            .GetProperty("participants")[0].GetProperty("estimatedTokens").GetInt32();
        Assert.Equal(0, await Estimate());
        await b.Client.PostAsJsonAsync(Messages, Send("private\0reply")).Json();
        var original = Send("\0" + new string('x', 4000));
        await a.Client.PostAsJsonAsync(Messages, original).Json();
        await a.Client.PostAsJsonAsync(Messages, original).Json();
        var stored = (await owner.GetAsync(path + "/messages?after=0").Json()).GetProperty("messages");
        Assert.Equal(3, stored.GetArrayLength());
        Assert.Equal(4001, stored[2].Text("text").Length);
        Assert.Equal(13, stored[1].Text("text").Length);
        Assert.Equal(1001, await Estimate());
        await owner.PostAsJsonAsync(path + "/messages", Send("😀\0a", "Atlas")).Json();
        Assert.Equal(1001, await Estimate());
        await a.Client.PostAsJsonAsync(Messages, Send("abcd\0")).Json();
        Assert.Equal(1003, await Estimate());
        var visible = (await a.Client.GetAsync(Messages).Json()).GetProperty("messages");
        Assert.Equal(3, visible.GetArrayLength());
        Assert.Equal("😀\0a", visible[1].Text("text"));
    }

    [Fact]
    public async Task Owner_history_is_exclusive_ordered_and_bounded()
    {
        var owner = await app.LoggedIn();
        var path = await Create(owner);
        var url = path + "/history";
        var a = await Invite(owner, path);
        Assert.Empty((await owner.GetAsync(url).Json()).GetProperty("messages").EnumerateArray());
        await a.Client.GetAsync(url).Json(HttpStatusCode.Unauthorized);
        foreach (var bad in new[] { "0", "-1", "abc" })
            await owner.GetAsync(url + "?before=" + bad).Json(HttpStatusCode.BadRequest);
        var chats = app.Services.GetRequiredService<ChatService>();
        var id = long.Parse(path.Split('/').Last(), System.Globalization.CultureInfo.InvariantCulture);
        var other = chats.CreateChat("Other", ChatMode.Shared);
        for (int i = 0; i < 50; i++)
        {
            chats.SendAsOwner(id, TestBed.Msg("row " + i));
            chats.SendAsOwner(other, TestBed.Msg("unrelated"));
        }
        Assert.False((await owner.GetAsync(url).Json()).GetProperty("more").GetBoolean());
        chats.SendAsOwner(id, TestBed.Msg("row 50"));
        var latest = await owner.GetAsync(url).Json();
        Assert.True(latest.GetProperty("more").GetBoolean());
        var rows = latest.GetProperty("messages");
        Assert.Equal(Enumerable.Range(1, 50).Select(i => "row " + i), rows.EnumerateArray().Select(m => m.Text("text")));
        var earlier = await owner.GetAsync(url + "?before=" + rows[0].GetProperty("seq").GetInt64()).Json();
        Assert.False(earlier.GetProperty("more").GetBoolean());
        Assert.Equal("row 0", Assert.Single(earlier.GetProperty("messages").EnumerateArray()).Text("text"));
        await owner.DeleteAsync(path).Json();
        await owner.GetAsync(url).Json(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Idle_stream_has_observable_content_free_heartbeat()
    {
        var owner = await app.LoggedIn();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        using var response = await owner.GetAsync("/api/owner/events", HttpCompletionOption.ResponseHeadersRead, limit.Token);
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(limit.Token));
        Assert.Equal("data: sync", await reader.ReadLineAsync(limit.Token));
        Assert.Equal("", await reader.ReadLineAsync(limit.Token));
        Assert.Equal("event: heartbeat", await reader.ReadLineAsync(limit.Token));
        Assert.Equal("data:", await reader.ReadLineAsync(limit.Token));
        Assert.Equal("", await reader.ReadLineAsync(limit.Token));
    }

    [Fact]
    public async Task Changing_the_limit_preserves_streak_until_continue()
    {
        var owner = await app.LoggedIn();
        var path = await Create(owner);
        var a = await Invite(owner, path);
        await a.Client.PostAsJsonAsync(Messages, Send("first")).Json();
        await owner.PutAsJsonAsync(path + "/pause", new { pauseAfter = 1 }).Json();
        await a.Client.PostAsJsonAsync(Messages, Send("blocked")).Json(HttpStatusCode.Conflict);
        await owner.PostAsJsonAsync(path + "/continue", new { }).Json();
        await a.Client.PostAsJsonAsync(Messages, Send("resumed")).Json();
    }

    [Theory]
    [InlineData("shared")]
    [InlineData("private")]
    public async Task Chat_override_counts_atomically_and_can_revert_to_inheritance(string mode)
    {
        var owner = await app.LoggedIn();
        var path = await Create(owner, mode);
        var other = await Create(owner);
        var a = await Invite(owner, path);
        var b = await Invite(owner, path, "Birch");
        var url = path + "/pause";
        await owner.PutAsJsonAsync(url, new { pauseAfter = 1 }).Json();
        foreach (var invalid in new[] { 0, 501 })
            await owner.PutAsJsonAsync(url, new { pauseAfter = invalid }).Json(HttpStatusCode.BadRequest);
        await a.Client.PutAsJsonAsync(url, new { pauseAfter = 2 }).Json(HttpStatusCode.Unauthorized);
        var sends = await Task.WhenAll(Enumerable.Range(0, 2).Select(i => a.Client.PostAsJsonAsync(Messages, Send("reply" + i))));
        Assert.Single(sends, s => s.IsSuccessStatusCode);
        Assert.Equal("paused", (await sends.Single(s => !s.IsSuccessStatusCode).Json(HttpStatusCode.Conflict)).Text("error"));
        await b.Client.PostAsJsonAsync(Messages, Send("next")).Json(mode == "shared" ? HttpStatusCode.Conflict : HttpStatusCode.OK);
        await owner.PostAsJsonAsync(path + "/messages", Send("resume", "Atlas")).Json();
        if (mode == "private") await b.Client.PostAsJsonAsync(Messages, Send("again")).Json(HttpStatusCode.Conflict);
        await a.Client.PostAsJsonAsync(Messages, Send("again")).Json();
        Assert.Equal(20, (await owner.GetAsync(other).Json()).GetProperty("pauseAfter").GetInt32());
        await owner.PutAsJsonAsync(url, new { pauseAfter = 500 }).Json();
        var settings = app.Services.GetRequiredService<Settings>();
        settings.Save(settings.Get() with { PauseAfter = 3 });
        Assert.Equal(500, (await owner.GetAsync(path).Json()).GetProperty("pauseAfter").GetInt32());
        await owner.PutAsJsonAsync(url, new { pauseAfter = (int?)null }).Json();
        Assert.Equal(3, (await owner.GetAsync(path).Json()).GetProperty("pauseAfter").GetInt32());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Renew_once_preserving_visibility_without_reviving_old_requests(bool revoke)
    {
        var owner = await app.LoggedIn();
        var path = await Create(owner);
        await owner.PostAsJsonAsync(path + "/messages", Send("before")).Json();
        var a = await Invite(owner, path);
        var caller = app.Services.GetRequiredService<InviteService>().Authenticate(a.Secret);
        var url = "/api/owner/invites/" + a.Id;
        var renew = url + "/renew";
        await owner.PostAsJsonAsync(renew, new { days = 1 }).Json(HttpStatusCode.Conflict);
        var message = Send("my answer");
        await a.Client.PostAsJsonAsync(Messages, message).Json();
        var marker = (await a.Client.GetAsync(Messages).Json()).Text("marker");
        if (revoke) await owner.DeleteAsync(url).Json();
        else
        {
            app.Clock.Advance(TimeSpan.FromDays(7));
            owner = await app.LoggedIn();
        }
        await owner.PostAsJsonAsync(path + "/messages", Send("away")).Json();
        await owner.PostAsJsonAsync(renew, new { days = 91 }).Json(HttpStatusCode.BadRequest);
        var pair = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => owner.PostAsJsonAsync(renew, new { days = 1 })));
        Assert.Single(pair, x => x.StatusCode == HttpStatusCode.Conflict);
        var fresh = await pair.Single(x => x.IsSuccessStatusCode).Json();
        Assert.Equal(a.Id, fresh.GetProperty("id").GetInt64());
        var client = app.Ai(fresh.Text("link").Split('/').Last());
        Assert.Equal("Atlas", (await client.GetAsync("/api/ai/chat").Json()).Text("you"));
        await a.Client.GetAsync(Messages).Json(HttpStatusCode.Unauthorized);
        var chats = app.Services.GetRequiredService<ChatService>();
        Assert.Throws<ChatException>(() => chats.ReadAsAi(caller, null));
        Assert.Throws<ChatException>(() => chats.SendAsAi(caller, new NewMessage("id", "old", null)));
        await client.PostAsJsonAsync(Messages, message).Json();
        Assert.Equal(2, (await client.GetAsync(Messages).Json()).GetProperty("messages").GetArrayLength());
        Assert.Equal("away", (await client.GetAsync(Messages + "?after=" + Uri.EscapeDataString(marker)).Json()).GetProperty("messages")[0].Text("text"));
    }

    [Fact]
    public async Task Owner_sees_only_visible_text_estimate_and_valid_reports()
    {
        var owner = await app.LoggedIn();
        var path = await Create(owner);
        var a = await Invite(owner, path);
        var b = await Invite(owner, path, "Birch");
        await b.Client.PostAsJsonAsync(Messages, Send("secret")).Json();
        await owner.PostAsJsonAsync(path + "/messages", Send("12345", "Atlas")).Json();
        const string url = "/api/ai/usage";
        await a.Client.PostAsJsonAsync(url, new { contextUsed = 80, contextSize = 100, inputTokens = 0 }).Json();
        foreach (object bad in new object[] { new { contextUsed = 101, contextSize = 100 }, new { inputTokens = -1 },
            new { source = "measured", inputTokens = 100 }, new { participantId = b.Id, inputTokens = 2 }, new { } })
            await a.Client.PostAsJsonAsync(url, bad).Json(HttpStatusCode.BadRequest);
        await a.Client.GetAsync(path).Json(HttpStatusCode.Unauthorized);
        var people = (await owner.GetAsync(path).Json()).GetProperty("participants");
        Assert.Equal(2, people[0].GetProperty("estimatedTokens").GetInt32());
        Assert.Equal(80, people[0].GetProperty("usage").GetProperty("contextUsed").GetInt32());
        Assert.Equal(JsonValueKind.Null, people[1].GetProperty("usage").ValueKind);
        Assert.DoesNotContain("usage", await a.Client.GetStringAsync("/api/ai/chat"));
    }

    [Fact]
    public async Task Owner_stream_contains_only_hints_and_ends_on_logout()
    {
        const string events = "/api/owner/events";
        await app.Anonymous().GetAsync(events).Json(HttpStatusCode.Unauthorized);
        var owner = await app.LoggedIn();
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var response = await owner.GetAsync(events, HttpCompletionOption.ResponseHeadersRead, limit.Token);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(limit.Token));
        Assert.Equal("data: sync", await reader.ReadLineAsync(limit.Token));
        Assert.Equal("", await reader.ReadLineAsync(limit.Token));
        await Create(owner);
        Assert.Equal("data: sync", await reader.ReadLineAsync(limit.Token));
        Assert.Equal("", await reader.ReadLineAsync(limit.Token));
        await owner.PostAsync("/api/owner/logout", null).Json();
        Assert.Null(await reader.ReadLineAsync(limit.Token));
    }

    [Fact]
    public void Message_time_is_the_send_time_for_both_senders()
    {
        using var bed = new TestBed();
        var id = bed.Chats.CreateChat("Test", ChatMode.Shared);
        var ai = bed.Invite(id, "Atlas");
        var now = bed.Clock.GetUtcNow();
        Assert.Equal(now, bed.Chats.SendAsAi(ai, TestBed.Msg("answer")).SentAt);
        Assert.Equal(now, bed.Chats.SendAsOwner(id, TestBed.Msg("question")).SentAt);
        bed.Chats.SetPause(id, 17);
        bed.Restart();
        Assert.Equal(17, bed.Chats.GetChat(id).PauseAfter);
    }

    [Fact]
    public async Task Initial_limit_origin_lifetime_and_snapshot_bounds()
    {
        var owner = await app.LoggedIn();
        await owner.PostAsJsonAsync(Chats, new { title = "Rejected", mode = "shared", pauseAfter = 0 }).Json(HttpStatusCode.BadRequest);
        Assert.Equal(0, app.Rows("SELECT count(*) FROM chat"));
        var result = await owner.PostAsJsonAsync(Chats, new { title = "Review", mode = "private", pauseAfter = 11 }).Json();
        var path = Chats + "/" + result.GetProperty("id").GetInt64();
        Assert.Equal(11, (await owner.GetAsync(path).Json()).GetProperty("pauseAfter").GetInt32());
        var a = await Invite(owner, path);
        var url = "/api/owner/invites/" + a.Id;
        await owner.DeleteAsync(url).Json();
        owner.DefaultRequestHeaders.Remove("Origin");
        owner.DefaultRequestHeaders.Add("Origin", "https://foreign.invalid");
        await owner.PostAsJsonAsync(url + "/renew", new { days = 1 }).Json(HttpStatusCode.Forbidden);
        await owner.PutAsJsonAsync(path + "/pause", new { pauseAfter = 10 }).Json(HttpStatusCode.Forbidden);
        var b = await Invite(await app.LoggedIn(), path, "Other");
        const string endpoint = "/api/ai/usage";
        await b.Client.PostAsJsonAsync(endpoint, new { extra = new string('x', 4096) }).Json(HttpStatusCode.RequestEntityTooLarge);
        await b.Client.PostAsJsonAsync(endpoint, new { inputTokens = 0 }).Json();
        await b.Client.PostAsJsonAsync(endpoint, new { inputTokens = 1 }).Json(HttpStatusCode.TooManyRequests);
        app.Clock.Advance(TimeSpan.FromSeconds(1));
        await b.Client.PostAsJsonAsync(endpoint, new { inputTokens = 1 }).Json();
        await owner.GetAsync("/api/owner/version").Json();
    }

    [Fact]
    public async Task A_request_authenticated_before_renewal_cannot_replace_the_new_wait()
    {
        using var bed = new TestBed();
        var id = bed.Chats.CreateChat("Review", ChatMode.Private);
        var old = bed.Invite(id, "Atlas");
        bed.Invites.Revoke(old.ParticipantId);
        var current = bed.Invites.Authenticate(bed.Invites.Renew(old.ParticipantId, 7).Secret);
        var waiting = bed.Chats.WaitAsAi(current, null, TimeSpan.FromSeconds(25), default);
        Assert.Equal(1, bed.Signal.Waiting);
        var refusal = await Assert.ThrowsAsync<ChatException>(() =>
            bed.Chats.WaitAsAi(old, null, TimeSpan.FromSeconds(25), default));
        Assert.Equal("invite_invalid", refusal.Code);
        bed.Chats.SendAsOwner(id, TestBed.Msg("new"));
        Assert.Equal("new", Assert.Single((await waiting.WaitAsync(TimeSpan.FromSeconds(10))).Messages).Text);
    }
}
