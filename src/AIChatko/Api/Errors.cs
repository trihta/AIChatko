using AIChatko.Chat;
using Microsoft.AspNetCore.Http.Features;

namespace AIChatko.Api;

/// <summary>Turns every failure into a short code, without paths, content or stack traces.</summary>
public static class Errors
{
    // Room for the largest allowed message when every byte is escaped as \u00XX.
    public const long MaxBody = 800_000;

    public static void UseErrorCodes(this WebApplication app) => app.Use(async (context, next) =>
    {
        context.Response.Headers["Content-Security-Policy"] =
            "default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'; base-uri 'none'; frame-ancestors 'none'; form-action 'self'";
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        context.Response.Headers["X-Robots-Tag"] = "noindex";
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        try
        {
            if (context.Request.ContentLength > MaxBody) throw new ChatException("request_too_large");
            if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit) limit.MaxRequestBodySize = MaxBody;
            await next();
            if (context.Response is { HasStarted: false, StatusCode: >= 400 } and { ContentLength: null })
                await Write(context, context.Response.StatusCode, context.Response.StatusCode switch
                {
                    404 => "not_found",
                    405 => "method_invalid",
                    415 => "content_type_invalid",
                    _ => "request_invalid",
                });
        }
        catch (ChatException e)
        {
            if (e.RetryAfterSeconds is { } seconds) context.Response.Headers.RetryAfter = seconds.ToString();
            await Write(context, Status(e.Code), e.Code);
        }
        catch (BadHttpRequestException e)
        {
            var tooLarge = e.StatusCode == StatusCodes.Status413PayloadTooLarge;
            await Write(context, e.StatusCode, tooLarge ? "request_too_large" : "request_invalid");
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client left while waiting. Nobody reads an answer.
        }
        catch (Exception e)
        {
            app.Logger.LogError(e, "Request failed");
            await Write(context, StatusCodes.Status500InternalServerError, "internal");
        }
    });

    public static Task Write(HttpContext context, int status, string code)
    {
        if (context.Response.HasStarted) return Task.CompletedTask;
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json; charset=utf-8";
        return context.Response.WriteAsync($$"""{"error":"{{code}}"}"""); // codes are fixed words that need no escaping
    }

    public static string Address(this HttpRequest request) => $"{request.Scheme}://{request.Host}";

    private static int Status(string code) => code switch
    {
        "invite_invalid" or "login_invalid" => StatusCodes.Status401Unauthorized,
        "origin_invalid" => StatusCodes.Status403Forbidden,
        "not_found" => StatusCodes.Status404NotFound,
        "invite_active" or "paused" or "send_id_reused" or "name_taken" or "password_changed" or "wait_replaced" => StatusCodes.Status409Conflict,
        "message_too_large" or "request_too_large" => StatusCodes.Status413PayloadTooLarge,
        "rate_limited" or "login_slowed" or "login_busy" => StatusCodes.Status429TooManyRequests,
        "shutting_down" => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status400BadRequest,
    };
}
