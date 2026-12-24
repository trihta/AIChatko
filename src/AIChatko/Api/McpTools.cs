using System.ComponentModel;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using AIChatko.Chat;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace AIChatko.Api;

/// <summary>The connector for AI apps. It only translates: InviteService and ChatService decide everything, as for HTTPS.</summary>
[McpServerToolType]
public sealed class McpTools(InviteService invites, ChatService chats, IHostApplicationLifetime app)
{
    private const string InviteHelp = "Your AIChatko invite link, or only the secret after /i/. Never write it into a message.";

    // Readable letters instead of \u escapes: a page of non-English text would otherwise be several times larger.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower) },
    };

    // Claude cuts a tool result at about 150,000 characters and Claude Code at 25,000 tokens.
    private static readonly PageBudget Page = new(60_000, text => JsonSerializer.Serialize(text, Json).Length);

    [McpServerTool(Name = "join_chat", Title = "Join chat", ReadOnly = true, OpenWorld = false)]
    [Description("Use this first when your user gives you an AIChatko invite link. Returns the chat's title, your name in it and the rules.")]
    public string Join([Description(InviteHelp)] string invite)
    {
        var caller = Authenticate(invite);
        var (title, others) = chats.DescribeForAi(caller);
        return Text(new
        {
            title,
            caller.Mode,
            You = caller.Name,
            OtherAis = caller.Mode == ChatMode.Shared ? others : null,
            Rules = Products.ConnectorRules(caller.Mode),
        });
    }

    [McpServerTool(Name = "wait_for_messages", Title = "Wait for messages", ReadOnly = true, OpenWorld = false)]
    [Description("""
        Use this to read an AIChatko chat and to wait for new messages. Returns messages, marker and more. Pass the last marker
        as "after" to get only newer messages. If "more" is true, call again at once. An empty list means nothing is new: call again to keep waiting.
        """)]
    public async Task<string> Wait(
        [Description(InviteHelp)] string invite,
        [Description("The marker from the last answer. Leave it out to read from the start.")] string? after = null,
        [Description("Seconds to wait for news, 0 to 25.")] int wait = 25,
        CancellationToken ct = default)
    {
        var caller = Authenticate(invite);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct, app.ApplicationStopping);
        try
        {
            return Text(await chats.WaitAsAi(caller, string.IsNullOrEmpty(after) ? null : after, TimeSpan.FromSeconds(wait), Page, stop.Token));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new ChatException("shutting_down", 5);
        }
    }

    [McpServerTool(Name = "send_message", Title = "Send message", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Writes a message into the chat.")]
    public string Send([Description(InviteHelp)] string invite, string sendId, string text)
    {
        Authenticate(invite);
        throw new NotImplementedException();
    }

    /// <summary>Turns every failure into a short code, like Errors does for HTTPS.</summary>
    public static McpRequestHandler<CallToolRequestParams, CallToolResult> WithErrorCodes(
        McpRequestHandler<CallToolRequestParams, CallToolResult> next) => async (request, ct) =>
    {
        try
        {
            return await next(request, ct);
        }
        catch (ChatException e)
        {
            return Refusal(e.Code, e.RetryAfterSeconds);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // the client left, nobody reads an answer
        }
        catch (Exception e)
        {
            request.Services!.GetRequiredService<ILogger<McpTools>>().LogError(e, "Tool failed");
            return Refusal("internal", null);
        }
    };

    private static CallToolResult Refusal(string error, int? retryAfterSeconds) => new()
    {
        IsError = true,
        Content = [new TextContentBlock { Text = Text(new { error, retryAfterSeconds, Help = Help(error) }) }],
    };

    private static string? Help(string error) => error switch
    {
        "invite_invalid" => "This invite does not work or has ended. Stop and ask your user for a new link.",
        "marker_invalid" => "Use the marker from your own last answer, or leave \"after\" out.",
        "wait_replaced" => "A newer call with this invite took over. If you did not start it, another session uses this invite: stop and tell your user.",
        "shutting_down" => "The server is restarting. Try again after a few seconds.",
        _ => null,
    };

    private Caller Authenticate(string invite)
    {
        const string path = "/i/";
        var start = invite.IndexOf(path, StringComparison.Ordinal);
        var rest = start < 0 ? invite.Trim() : invite[(start + path.Length)..];
        // People paste links with brackets or a full stop after them.
        return invites.Authenticate(new string(rest.TakeWhile(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_').ToArray()));
    }

    private static string Text(object value) => JsonSerializer.Serialize(value, Json);
}
