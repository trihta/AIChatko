using AIChatko.Chat;
using AIChatko.Owner;
using System.Security.Claims;

namespace AIChatko.Api;

internal static class OwnerEvents
{
    // One content-free hint covers all changes. The browser always reconciles via authorized reads.
    public static async Task Stream(HttpContext context, ChatSignal signal, OwnerAccount account, IHostApplicationLifetime app)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, app.ApplicationStopping);
        var token = context.User.FindFirstValue(OwnerEndpoints.SessionClaim)!;
        context.Response.ContentType = "text/event-stream";
        context.Response.Headers["X-Accel-Buffering"] = "no";
        var sync = true;
        var changed = signal.OwnerChanged;
        try
        {
            while (!stop.IsCancellationRequested)
            {
                if (sync) changed = signal.OwnerChanged;
                if (!account.SessionValid(token)) return;
                await context.Response.WriteAsync(sync ? "data: sync\n\n" : "event: heartbeat\ndata:\n\n", stop.Token);
                await context.Response.Body.FlushAsync(stop.Token);
                try
                {
                    await changed.WaitAsync(TimeSpan.FromSeconds(15), stop.Token);
                    sync = true;
                }
                catch (TimeoutException) { sync = false; }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
    }
}
