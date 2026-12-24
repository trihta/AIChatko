using System.Security.Claims;
using AIChatko.Chat;
using AIChatko.Owner;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace AIChatko.Api;

public static class OwnerEndpoints
{
    public const string SessionClaim = "session";

    private record LoginRequest(string? Name, string? Password);
    private record PasswordRequest(string? Current, string? New);
    private record PauseRequest([property: System.Text.Json.Serialization.JsonRequired] int? PauseAfter);
    private record ChatRequest(string? Title, ChatMode? Mode, int? PauseAfter);
    private record RenewRequest(int? Days);
    private record InviteRequest(string? Name, Product? Product, int? Days, bool? SeeHistory);

    public static void MapOwner(this WebApplication app)
    {
        var open = app.MapGroup("/api/owner").AddEndpointFilter(RequireSameSite);
        var owner = app.MapGroup("/api/owner").RequireAuthorization().AddEndpointFilter(RequireSameSite);

        owner.MapGet("/version", () => new { Version = Commands.Version });
        owner.MapGet("/events", OwnerEvents.Stream);
        open.MapPost("/login", async (LoginRequest request, HttpContext context, OwnerAccount account, LoginThrottle throttle) =>
            await SignIn(context, account, await CheckPassword(context, account, throttle, request.Name, request.Password)));

        owner.MapPost("/logout", async (HttpContext context, OwnerAccount account) =>
        {
            account.EndSession(context.User.FindFirstValue(SessionClaim)!);
            await context.SignOutAsync();
            return Results.Ok();
        });

        owner.MapPost("/password", async (PasswordRequest request, HttpContext context, OwnerAccount account, LoginThrottle throttle) =>
        {
            var stamp = await CheckPassword(context, account, throttle, account.Name, request.Current);
            return await SignIn(context, account, account.ChangePassword(stamp, request.New ?? ""));
        });

        owner.MapGet("/chats", (ChatService chats) => chats.ListChats());
        owner.MapPost("/chats", (ChatRequest request, ChatService chats) =>
            new { Id = chats.CreateChat(request.Title ?? "", request.Mode ?? throw new ChatException("mode_invalid"), request.PauseAfter) });
        owner.MapGet("/chats/{id:long}", (long id, ChatService chats) => chats.GetChat(id));
        owner.MapPut("/chats/{id:long}/pause", (long id, PauseRequest request, ChatService chats) =>
            Done(() => chats.SetPause(id, request.PauseAfter)));
        owner.MapDelete("/chats/{id:long}", (long id, ChatService chats) => Done(() => chats.DeleteChat(id)));

        owner.MapGet("/chats/{id:long}/history", (long id, long? before, long? after, ChatService chats) =>
            chats.OwnerHistory(id, before, after));
        owner.MapGet("/chats/{id:long}/messages", (long id, long? after, ChatService chats) => chats.ReadAsOwner(id, after ?? 0));
        owner.MapPost("/chats/{id:long}/messages", (long id, AiEndpoints.SendRequest message, ChatService chats) =>
            chats.SendAsOwner(id, message.ToMessage()));
        owner.MapPost("/chats/{id:long}/continue", (long id, ChatService chats) => Done(() => chats.Continue(id)));

        owner.MapPost("/chats/{id:long}/invites", (long id, InviteRequest request, HttpContext context, InviteService invites) =>
        {
            // Limit the number before it becomes a TimeSpan, which cannot hold every integer of days.
            var lifetime = request.Days is { } days ? TimeSpan.FromDays(Math.Clamp(days, 0, 1000)) : (TimeSpan?)null;
            var invite = invites.Create(id, request.Name ?? "", request.Product ?? Product.Other, lifetime, request.SeeHistory ?? true);
            return new { Id = invite.ParticipantId, Link = $"{context.Request.Address()}/i/{invite.Secret}", invite.ExpiresAt };
        });
        owner.MapPost("/invites/{id:long}/renew", (long id, RenewRequest request, HttpContext context, InviteService invites) =>
        {
            var invite = invites.Renew(id, request.Days);
            return new { Id = id, Link = $"{context.Request.Address()}/i/{invite.Secret}", invite.ExpiresAt };
        });
        owner.MapDelete("/invites/{id:long}", (long id, InviteService invites) => Done(() => invites.Revoke(id)));

        owner.MapGet("/settings", (Settings settings) => settings.Get());
        owner.MapPut("/settings", (Limits limits, Settings settings) => Done(() => settings.Save(limits)));
    }

    private static async Task<string> CheckPassword(HttpContext context, OwnerAccount account, LoginThrottle throttle, string? name, string? password)
    {
        if (!OwnerAccount.Plausible(name ?? "", password ?? "")) throw new ChatException("login_invalid");
        var address = LoginThrottle.Key(context.Connection.RemoteIpAddress);
        if (throttle.Blocked(address) is { } early) throw Slowed(early); // no place in the queue for blocked addresses
        using var check = await throttle.StartCheck(address, context.RequestAborted) ?? throw new ChatException("login_busy", 1);
        if (throttle.TryBegin(address) is { } wait) throw Slowed(wait);
        var stamp = account.Verify(name ?? "", password ?? "") ?? throw new ChatException("login_invalid");
        throttle.Succeeded(address);
        return stamp;
    }

    private static ChatException Slowed(TimeSpan wait) => new("login_slowed", (int)Math.Ceiling(wait.TotalSeconds));

    private static async Task<IResult> SignIn(HttpContext context, OwnerAccount account, string stamp)
    {
        var identity = new ClaimsIdentity([new(ClaimTypes.Name, account.Name), new(SessionClaim, account.StartSession(stamp))],
            CookieAuthenticationDefaults.AuthenticationScheme);
        await context.SignInAsync(new ClaimsPrincipal(identity), new AuthenticationProperties { IsPersistent = true });
        return Results.Ok();
    }

    /// <summary>Refuses changes that another website asks the owner's browser to make.</summary>
    private static async ValueTask<object?> RequireSameSite(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var request = context.HttpContext.Request;
        if (!HttpMethods.IsGet(request.Method) && request.Headers.Origin != request.Address()) throw new ChatException("origin_invalid");
        var result = await next(context);
        if (!HttpMethods.IsGet(request.Method) && !request.Path.Value!.EndsWith("/messages", StringComparison.Ordinal))
            context.HttpContext.RequestServices.GetRequiredService<ChatSignal>().NotifyOwner();
        return result;
    }

    private static IResult Done(Action action)
    {
        action();
        return Results.Ok();
    }
}
