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

        ai.MapGet("/messages", async (HttpContext context, string? after, int? wait, InviteService invites, ChatService chats,
            IHostApplicationLifetime app) =>
        {
            var caller = Authenticate(context, invites);
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, app.ApplicationStopping);
            try
            {
                return await chats.WaitAsAi(caller, string.IsNullOrEmpty(after) ? null : after, TimeSpan.FromSeconds(wait ?? 0), stop.Token);
            }
            catch (OperationCanceledException) when (!context.RequestAborted.IsCancellationRequested)
            {
                throw new ChatException("shutting_down", 5); // otherwise a restart would last as long as the longest wait
            }
        });

        ai.MapPost("/usage", async (HttpContext context, InviteService invites, ChatService chats) =>
        {
            var caller = Authenticate(context, invites);
            if (!context.Request.HasJsonContentType()) return Results.StatusCode(415);
            var buffer = new byte[4097];
            var count = await context.Request.Body.ReadAtLeastAsync(buffer, buffer.Length,
                throwOnEndOfStream: false, cancellationToken: context.RequestAborted);
            if (count == buffer.Length) throw new ChatException("request_too_large");
            try
            {
                var report = System.Text.Json.JsonSerializer.Deserialize<UsageReport>(
                    buffer.AsSpan(0, count), System.Text.Json.JsonSerializerOptions.Web);
                chats.Report(caller, report ?? throw new ChatException("usage_invalid"));
                return Results.Ok();
            }
            catch (System.Text.Json.JsonException) { throw new ChatException("usage_invalid"); }
        });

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
