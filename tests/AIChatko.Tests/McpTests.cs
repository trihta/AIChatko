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
}
