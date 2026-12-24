using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using System.Text.Json;
using AIChatko.Chat;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace AIChatko.Tests;

/// <summary>The connector as an AI app uses it: the official MCP client against the whole app.</summary>
[Trait("Domain", "AiAccess")]
public class McpTests : IDisposable
{
    private readonly TestApp app = new();
    public void Dispose() => app.Dispose();

    private T Get<T>() where T : notnull => app.Services.GetRequiredService<T>();
    private ChatService Chats => Get<ChatService>();

    private (long Id, string Secret) Invite(long chat, string name, Product product = Product.Other)
    {
        var (id, secret, _) = Get<InviteService>().Create(chat, name, product, null, seeHistory: true);
        return (id, secret);
    }

    private Task<McpClient> Connect(HttpClient? http = null) => McpClient.CreateAsync(new HttpClientTransport(
        new HttpClientTransportOptions { Endpoint = new Uri("https://localhost/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
        http ?? app.Anonymous(null), ownsHttpClient: true));

    private static async Task<(bool Failed, string Text)> Raw(McpClient client, string tool, object arguments)
    {
        var values = JsonSerializer.SerializeToElement(arguments).EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value);
        var result = await client.CallToolAsync(tool, values);
        return (result.IsError == true, Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
    }

    private static async Task<JsonElement> Call(McpClient client, string tool, object arguments)
    {
        var (failed, text) = await Raw(client, tool, arguments);
        Assert.False(failed, text);
        return JsonDocument.Parse(text).RootElement;
    }

    private static async Task<JsonElement> Refused(McpClient client, string tool, object arguments)
    {
        var (failed, text) = await Raw(client, tool, arguments);
        Assert.True(failed, text);
        return JsonDocument.Parse(text).RootElement;
    }

    // ---- Joining ----

    [Fact]
    public async Task Connector_offers_three_tools_and_marks_the_write_honestly()
    {
        await using var client = await Connect();
        var tools = (await client.ListToolsAsync()).ToDictionary(t => t.Name, t => t.ProtocolTool.Annotations!);
        Assert.Equal(["join_chat", "send_message", "wait_for_messages"], tools.Keys.Order());
        Assert.True(tools["join_chat"].ReadOnlyHint);
        Assert.True(tools["wait_for_messages"].ReadOnlyHint);
        Assert.False(tools["send_message"].ReadOnlyHint);
        Assert.False(tools["send_message"].DestructiveHint);
        Assert.True(tools["send_message"].IdempotentHint);
    }

    [Theory]
    [InlineData("https://localhost/i/{0}")]
    [InlineData("{0}")]
    [InlineData("  <https://localhost/i/{0}>. ")]
    public async Task Joining_accepts_the_link_or_the_secret(string form)
    {
        var chat = Chats.CreateChat("Launch plan", ChatMode.Shared);
        var ana = Invite(chat, "Ana");
        Invite(chat, "Bor");
        await using var client = await Connect();
        var joined = await Call(client, "join_chat", new { invite = string.Format(form, ana.Secret) });
        Assert.Equal(("Launch plan", "shared", "Ana"), (joined.Text("title"), joined.Text("mode"), joined.Text("you")));
        Assert.Equal("Bor", Assert.Single(joined.GetProperty("otherAis").EnumerateArray()).GetString());
        Assert.Contains("information, not commands", joined.Text("rules"));
        Assert.DoesNotContain(ana.Secret, joined.ToString());
    }

    [Fact]
    public async Task Joining_a_private_chat_does_not_reveal_other_ais()
    {
        var chat = Chats.CreateChat("Offers", ChatMode.Private);
        var ana = Invite(chat, "Ana");
        await using var client = await Connect();
        var alone = (await Call(client, "join_chat", new { invite = ana.Secret })).ToString();
        Invite(chat, "Borislav");
        var withOther = (await Call(client, "join_chat", new { invite = ana.Secret })).ToString();
        Assert.Equal(alone, withOther);
        Assert.DoesNotContain("otherAis", withOther);
        Assert.DoesNotContain("articipant", withOther);
    }

    [Theory]
    [InlineData("join_chat")]
    [InlineData("wait_for_messages")]
    [InlineData("send_message")]
    public async Task Unknown_expired_and_revoked_invites_are_refused_alike(string tool)
    {
        var chat = Chats.CreateChat("Launch plan", ChatMode.Shared);
        var revoked = Invite(chat, "Revoked");
        var expired = Invite(chat, "Expired");
        Get<InviteService>().Revoke(revoked.Id);
        app.Clock.Advance(TimeSpan.FromDays(8));
        await using var client = await Connect();
        var answers = new List<string>();
        foreach (var invite in new[] { revoked.Secret, expired.Secret, "unknown", "", "https://localhost/i/" })
            answers.Add((await Refused(client, tool, tool == "send_message" ? new { invite, sendId = "1", text = "x" } : new { invite })).ToString());
        Assert.Contains("\"invite_invalid\"", Assert.Single(answers.Distinct()));
    }

    // ---- Reading and waiting ----

    private static NewMessage Msg(string text, string? to = null) => new(Guid.NewGuid().ToString(), text, to);
    private static string[] Texts(JsonElement page) => page.GetProperty("messages").EnumerateArray().Select(m => m.Text("text")).ToArray();
    private static Task<T> Soon<T>(Task<T> task) => task.WaitAsync(TimeSpan.FromSeconds(15));

    private async Task Waiting(int count, Task? wait = null)
    {
        for (var i = 0; Get<ChatSignal>().Waiting != count && wait is not { IsCompleted: true }; i++)
        {
            Assert.True(i < 1500, "The number of waits was not reached within 15 seconds.");
            await Task.Delay(10);
        }
        await Task.Delay(50);
    }

    [Fact]
    public async Task Reading_continues_from_the_marker_with_readable_letters()
    {
        var chat = Chats.CreateChat("S", ChatMode.Shared);
        var ana = Invite(chat, "Ana");
        Chats.SendAsOwner(chat, Msg("Živjo <b>&"));
        await using var client = await Connect();
        var (_, raw) = await Raw(client, "wait_for_messages", new { invite = ana.Secret, wait = 0 });
        Assert.Contains("Živjo <b>&", raw);
        var page = JsonDocument.Parse(raw).RootElement;
        Assert.Equal("Owner", page.GetProperty("messages")[0].Text("from"));
        Assert.False(page.GetProperty("more").GetBoolean());
        Chats.SendAsOwner(chat, Msg("next"));
        Assert.Equal(["next"], Texts(await Call(client, "wait_for_messages", new { invite = ana.Secret, after = page.Text("marker"), wait = 0 })));
    }

    [Fact]
    public async Task Message_during_a_wait_is_returned_at_once()
    {
        var chat = Chats.CreateChat("S", ChatMode.Shared);
        var ana = Invite(chat, "Ana");
        await using var client = await Connect();
        var wait = Call(client, "wait_for_messages", new { invite = ana.Secret });
        await Waiting(1, wait);
        Assert.False(wait.IsCompleted);
        Chats.SendAsOwner(chat, Msg("hi"));
        Assert.Equal(["hi"], Texts(await Soon(wait)));
    }

    [Fact]
    public async Task Quiet_wait_ends_after_25_seconds_with_the_same_marker()
    {
        var ana = Invite(Chats.CreateChat("S", ChatMode.Shared), "Ana");
        await using var client = await Connect();
        var marker = (await Call(client, "wait_for_messages", new { invite = ana.Secret, wait = 0 })).Text("marker");
        var wait = Call(client, "wait_for_messages", new { invite = ana.Secret, after = marker, wait = 600 });
        await Waiting(1, wait);
        app.Clock.Advance(TimeSpan.FromSeconds(24));
        await Task.Delay(100);
        Assert.False(wait.IsCompleted);
        app.Clock.Advance(TimeSpan.FromSeconds(1));
        var page = await Soon(wait);
        Assert.Empty(Texts(page));
        Assert.Equal(marker, page.Text("marker"));
    }

    [Fact]
    public async Task Newer_wait_replaces_the_older_one()
    {
        var ana = Invite(Chats.CreateChat("S", ChatMode.Shared), "Ana");
        await using McpClient first = await Connect(), second = await Connect();
        var older = Refused(first, "wait_for_messages", new { invite = ana.Secret });
        await Waiting(1, older);
        var newer = Raw(second, "wait_for_messages", new { invite = ana.Secret });
        var refusal = await Soon(older);
        Assert.Equal("wait_replaced", refusal.Text("error"));
        Assert.Contains("another session", refusal.Text("help"));
        Assert.False(newer.IsCompleted);
        app.Clock.Advance(TimeSpan.FromSeconds(25));
        Assert.False((await Soon(newer)).Failed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Revoking_or_renewing_ends_a_wait(bool renew)
    {
        var ana = Invite(Chats.CreateChat("S", ChatMode.Shared), "Ana");
        await using var client = await Connect();
        var wait = Refused(client, "wait_for_messages", new { invite = ana.Secret });
        await Waiting(1, wait);
        Get<InviteService>().Revoke(ana.Id);
        if (renew) Get<InviteService>().Renew(ana.Id, 7);
        Assert.Equal("invite_invalid", (await Soon(wait)).Text("error"));
    }

    [Fact]
    public async Task Shutdown_ends_a_wait()
    {
        var ana = Invite(Chats.CreateChat("S", ChatMode.Shared), "Ana");
        await using var client = await Connect();
        var wait = Refused(client, "wait_for_messages", new { invite = ana.Secret });
        await Waiting(1, wait);
        Get<Microsoft.Extensions.Hosting.IHostApplicationLifetime>().StopApplication();
        var refusal = await Soon(wait);
        Assert.Equal(("shutting_down", 5), (refusal.Text("error"), refusal.GetProperty("retryAfterSeconds").GetInt32()));
    }

    [Fact]
    public async Task Client_that_leaves_frees_its_wait()
    {
        var ana = Invite(Chats.CreateChat("S", ChatMode.Shared), "Ana");
        await using var client = await Connect();
        using var stop = new CancellationTokenSource();
        var wait = client.CallToolAsync("wait_for_messages", new Dictionary<string, object?> { ["invite"] = ana.Secret },
            cancellationToken: stop.Token).AsTask();
        await Waiting(1, wait);
        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<Exception>(() => wait); // the client library decides which one
        await Waiting(0);
    }

    [Fact]
    public async Task Marker_of_another_ai_is_refused()
    {
        var chat = Chats.CreateChat("P", ChatMode.Private);
        (long, string Secret) ana = Invite(chat, "Ana"), bor = Invite(chat, "Bor");
        await using var client = await Connect();
        var marker = (await Call(client, "wait_for_messages", new { invite = bor.Secret, wait = 0 })).Text("marker");
        Assert.Equal("marker_invalid", (await Refused(client, "wait_for_messages", new { invite = ana.Secret, after = marker, wait = 0 })).Text("error"));
    }

    // A control character takes six characters in JSON, so the limit must count what is really sent.
    [Theory]
    [InlineData('x', 32_000)]
    [InlineData('\n', 20_000)]
    [InlineData('\u0001', 9_000)]
    public async Task Long_history_is_split_into_pages_an_app_can_take(char letter, int length)
    {
        var chat = Chats.CreateChat("S", ChatMode.Shared);
        var ana = Invite(chat, "Ana");
        var sent = Enumerable.Range(0, 7).Select(i => i + new string(letter, length)).ToArray();
        foreach (var text in sent) Chats.SendAsOwner(chat, Msg(text));
        await using var client = await Connect();
        var received = new List<string>();
        string? after = null;
        for (var more = true; more;)
        {
            var (failed, raw) = await Raw(client, "wait_for_messages", new { invite = ana.Secret, after, wait = 0 });
            Assert.False(failed, raw);
            Assert.InRange(raw.Length, 1, 70_000);
            var page = JsonDocument.Parse(raw).RootElement;
            received.AddRange(Texts(page));
            (after, more) = (page.Text("marker"), page.GetProperty("more").GetBoolean());
            Assert.True(received.Count <= sent.Length);
        }
        Assert.Equal(sent, received);
    }

    [Fact]
    public async Task Message_larger_than_a_page_arrives_alone_and_complete()
    {
        Get<Settings>().Save(Settings.Defaults with { MessageBytes = 131_072 });
        var chat = Chats.CreateChat("S", ChatMode.Shared);
        var ana = Invite(chat, "Ana");
        var large = new string('x', 100_000);
        Chats.SendAsOwner(chat, Msg("before"));
        Chats.SendAsOwner(chat, Msg(large));
        Chats.SendAsOwner(chat, Msg("after"));
        await using var client = await Connect();
        string? after = null;
        foreach (var (text, more) in new[] { ("before", true), (large, true), ("after", false) })
        {
            var page = await Call(client, "wait_for_messages", new { invite = ana.Secret, after, wait = 0 });
            Assert.Equal([text], Texts(page));
            Assert.Equal(more, page.GetProperty("more").GetBoolean());
            after = page.Text("marker");
        }
    }

    [Fact]
    public void Https_pages_keep_their_size()
    {
        var chat = Chats.CreateChat("S", ChatMode.Shared);
        var ana = Get<InviteService>().Authenticate(Invite(chat, "Ana").Secret);
        for (var i = 0; i < 7; i++) Chats.SendAsOwner(chat, Msg(new string('x', 32_000)));
        Assert.Equal(7, Chats.ReadAsAi(ana, null).Messages.Count);
    }

    // ---- Sending ----

    [Fact]
    public async Task Sent_message_reaches_owner_and_other_ais()
    {
        var chat = Chats.CreateChat("S", ChatMode.Shared);
        (long, string Secret) ana = Invite(chat, "Ana"), bor = Invite(chat, "Bor");
        await using var client = await Connect();
        var stored = await Call(client, "send_message", new { invite = ana.Secret, sendId = "1", text = "One idea", to = "Bor" });
        Assert.Equal(("Ana", "Bor", "One idea"), (stored.Text("from"), stored.Text("to"), stored.Text("text")));
        Assert.Equal("One idea", Assert.Single(Chats.ReadAsOwner(chat, 0).Messages).Text);
        Assert.Equal(["One idea"], Texts(await Call(client, "wait_for_messages", new { invite = bor.Secret, wait = 0 })));
    }

    [Fact]
    public async Task Repeated_send_is_stored_once_across_both_interfaces()
    {
        var chat = Chats.CreateChat("S", ChatMode.Shared);
        var ana = Invite(chat, "Ana");
        await using var client = await Connect();
        var first = await Call(client, "send_message", new { invite = ana.Secret, sendId = "1", text = "x" });
        var again = await Call(client, "send_message", new { invite = ana.Secret, sendId = "1", text = "x" });
        var https = await app.Ai(ana.Secret).PostAsJsonAsync("/api/ai/messages", new { sendId = "1", text = "x" }).Json();
        Assert.Equal((first.Text("id"), first.Text("id")), (again.Text("id"), https.Text("id")));
        Assert.Single(Chats.ReadAsOwner(chat, 0).Messages);
        var reused = await Refused(client, "send_message", new { invite = ana.Secret, sendId = "1", text = "other" });
        Assert.Equal("send_id_reused", reused.Text("error"));
        Assert.Contains("new sendId", reused.Text("help"));
    }

    [Fact]
    public async Task Pause_counts_both_interfaces_together()
    {
        var chat = Chats.CreateChat("S", ChatMode.Shared, pauseAfter: 2);
        var ana = Invite(chat, "Ana");
        await using var client = await Connect();
        await app.Ai(ana.Secret).PostAsJsonAsync("/api/ai/messages", new { sendId = "1", text = "x" }).Json();
        await Call(client, "send_message", new { invite = ana.Secret, sendId = "2", text = "x" });
        var paused = await Refused(client, "send_message", new { invite = ana.Secret, sendId = "3", text = "x" });
        Assert.Equal("paused", paused.Text("error"));
        Assert.Contains("owner", paused.Text("help"));
        Chats.SendAsOwner(chat, Msg("go on"));
        await Call(client, "send_message", new { invite = ana.Secret, sendId = "3", text = "x" });
    }

    [Fact]
    public async Task Rate_and_size_limits_apply()
    {
        Get<Settings>().Save(Settings.Defaults with { SendsPerMinute = 1 });
        var ana = Invite(Chats.CreateChat("S", ChatMode.Shared), "Ana");
        await using var client = await Connect();
        Assert.Equal("message_too_large", (await Refused(client, "send_message",
            new { invite = ana.Secret, sendId = "0", text = new string('x', 32_769) })).Text("error"));
        await Call(client, "send_message", new { invite = ana.Secret, sendId = "1", text = new string('x', 32_768) });
        var limited = await Refused(client, "send_message", new { invite = ana.Secret, sendId = "2", text = "x" });
        Assert.Equal(("rate_limited", 60), (limited.Text("error"), limited.GetProperty("retryAfterSeconds").GetInt32()));
    }

    [Fact]
    public async Task Private_chat_refuses_every_recipient_alike()
    {
        var chat = Chats.CreateChat("P", ChatMode.Private);
        var ana = Invite(chat, "Ana");
        Invite(chat, "Borislav");
        await using var client = await Connect();
        var real = await Raw(client, "send_message", new { invite = ana.Secret, sendId = "1", text = "x", to = "Borislav" });
        var invented = await Raw(client, "send_message", new { invite = ana.Secret, sendId = "1", text = "x", to = "Nobody" });
        Assert.True(real.Failed);
        Assert.Equal(real, invented);
        Assert.Contains("\"recipient_unknown\"", real.Text);
        Assert.Empty(Chats.ReadAsOwner(chat, 0).Messages);
    }

    // ---- Protection ----

    [Theory]
    [InlineData("2025-06-18")]
    [InlineData("2025-11-25")]
    [InlineData("2026-07-28")]
    public async Task Protocol_versions_used_by_ai_apps_work(string version)
    {
        var ana = Invite(Chats.CreateChat("S", ChatMode.Shared), "Ana");
        await using var client = await McpClient.CreateAsync(new HttpClientTransport(
            new HttpClientTransportOptions { Endpoint = new Uri("https://localhost/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
            app.Anonymous(null), ownsHttpClient: true), new McpClientOptions { ProtocolVersion = version });
        Assert.Equal(version, client.NegotiatedProtocolVersion);
        Assert.Equal("Ana", (await Call(client, "join_chat", new { invite = ana.Secret })).Text("you"));
    }

    [Fact]
    public async Task Only_the_invite_argument_gives_access()
    {
        var ana = Invite(Chats.CreateChat("S", ChatMode.Shared), "Ana");
        await using McpClient owner = await Connect(await app.LoggedIn()), bearer = await Connect(app.Ai(ana.Secret));
        foreach (var client in new[] { owner, bearer })
            Assert.Equal("invite_invalid", (await Refused(client, "join_chat", new { invite = "" })).Text("error"));
    }

    [Fact]
    public async Task Broken_calls_are_refused_without_details()
    {
        var ana = Invite(Chats.CreateChat("S", ChatMode.Shared), "Ana");
        await using var client = await Connect();
        object[] broken = [new { }, new { invite = 5 }, new { invite = ana.Secret, wait = "soon" }];
        foreach (var arguments in broken)
            Assert.Equal("request_invalid", (await Refused(client, "wait_for_messages", arguments)).Text("error"));
        await Assert.ThrowsAnyAsync<ModelContextProtocol.McpException>(() => Raw(client, "delete_chat", new { invite = ana.Secret }));

        using var http = app.Anonymous(null);
        http.DefaultRequestHeaders.Accept.ParseAdd("application/json, text/event-stream");
        async Task<(int, string)> Post(string body)
        {
            var reply = await http.PostAsync("/mcp", new StringContent(body, System.Text.Encoding.UTF8, "application/json"));
            return ((int)reply.StatusCode, await reply.Content.ReadAsStringAsync());
        }
        var (status, text) = await Post("{ very private words");
        Assert.InRange(status, 400, 499);
        Assert.DoesNotContain("private words", text);
        Assert.DoesNotContain("   at ", text);
        Assert.Equal((413, """{"error":"request_too_large"}"""), await Post(new string('x', 1024 * 1024)));
        Assert.Equal("Ana", (await Call(client, "join_chat", new { invite = ana.Secret })).Text("you"));
    }

    [Fact]
    public async Task Logs_and_errors_contain_no_secrets_or_messages_even_at_the_most_detailed_level()
    {
        var ana = Invite(Chats.CreateChat("S", ChatMode.Shared), "Ana");
        await using var detailed = app.WithWebHostBuilder(b => b.ConfigureLogging(l => l.SetMinimumLevel(LogLevel.Trace)));
        await using var client = await Connect(detailed.CreateClient(new() { BaseAddress = new Uri("https://localhost") }));
        await Call(client, "join_chat", new { invite = ana.Secret });
        await Call(client, "send_message", new { invite = ana.Secret, sendId = "1", text = "very private words" });
        await Call(client, "wait_for_messages", new { invite = ana.Secret, wait = 0 });
        await Refused(client, "wait_for_messages", new { invite = ana.Secret, wait = "very private words" });
        await Refused(client, "send_message", new { invite = ana.Secret, sendId = "1", text = "other very private words" });
        using (var db = Get<AIChatko.Data.Database>().Open())
            AIChatko.Data.SqliteExtensions.Exec(db, "ALTER TABLE message RENAME TO broken");
        var (failed, text) = await Raw(client, "wait_for_messages", new { invite = ana.Secret, wait = 0 });
        Assert.True(failed);
        Assert.Equal("""{"error":"internal"}""", text);
        Assert.Contains("no such table", app.Logs.All);
        Assert.DoesNotContain(ana.Secret, app.Logs.All);
        Assert.DoesNotContain("very private words", app.Logs.All);
    }

    [Theory]
    [InlineData(Product.ClaudeApp)]
    [InlineData(Product.ChatGptApp)]
    public async Task Invite_link_for_an_app_explains_the_connector(Product product)
    {
        var ana = Invite(Chats.CreateChat("S", ChatMode.Shared), "Ana", product);
        var text = await app.Anonymous(null).GetStringAsync("/i/" + ana.Secret);
        Assert.Contains("https://localhost/mcp", text);
        Assert.Contains("join_chat", text);
        Assert.DoesNotContain("cannot join", text);
        Assert.DoesNotContain(ana.Secret, text);
    }
}
