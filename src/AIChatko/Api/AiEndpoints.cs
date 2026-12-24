using AIChatko.Chat;

namespace AIChatko.Api;

public static class AiEndpoints
{
    public record SendRequest(string? SendId, string? Text, string? To)
    {
        public NewMessage ToMessage() => new(SendId ?? "", Text ?? "", To);
    }

    public static void MapAi(this WebApplication app)
    {
        app.MapGet("/i/{secret}", (string secret, HttpContext context, InviteService invites, ChatService chats) =>
        {
            var caller = invites.Authenticate(secret);
            var text = Products.JoinInstructions(caller, chats.DescribeForAi(caller).Title, context.Request.Address());
            return Results.Text(text, "text/plain; charset=utf-8");
        });

        var ai = app.MapGroup("/api/ai");

        ai.MapGet("/chat", (HttpContext context, InviteService invites, ChatService chats) =>
        {
            var caller = Authenticate(context, invites);
            var (title, others) = chats.DescribeForAi(caller);
            return caller.Mode == ChatMode.Shared
                ? Results.Ok(new { title, caller.Mode, You = caller.Name, OtherAis = others })
                : Results.Ok(new { title, caller.Mode, You = caller.Name });
        });

        ai.MapGet("/messages", (HttpContext context, string? after, int? wait, InviteService invites, ChatService chats) =>
            chats.WaitAsAi(Authenticate(context, invites), string.IsNullOrEmpty(after) ? null : after,
                TimeSpan.FromSeconds(wait ?? 0), context.RequestAborted));

        ai.MapPost("/messages", (HttpContext context, SendRequest message, InviteService invites, ChatService chats) =>
            chats.SendAsAi(Authenticate(context, invites), message.ToMessage()));
    }

    private static Caller Authenticate(HttpContext context, InviteService invites)
    {
        const string scheme = "Bearer ";
        var header = context.Request.Headers.Authorization.ToString();
        return invites.Authenticate(header.StartsWith(scheme, StringComparison.OrdinalIgnoreCase) ? header[scheme.Length..].Trim() : "");
    }
}
