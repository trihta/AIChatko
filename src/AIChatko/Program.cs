using System.Text.Json;
using System.Text.Json.Serialization;
using AIChatko;
using AIChatko.Api;
using AIChatko.Chat;
using AIChatko.Data;
using AIChatko.Owner;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);
var dataDir = Path.GetFullPath(builder.Configuration["DataDir"] ?? "appdata");

if (Commands.TryRun(args, Console.In, Console.Out, OpenDatabase) is { } exitCode) return exitCode;

// Request paths can contain invite secrets, so the framework must not log them.
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.None);
builder.Logging.AddFilter("ModelContextProtocol", LogLevel.Warning); // its detailed logs contain whole calls

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(_ => OpenDatabase());
builder.Services.AddSingleton<Settings>();
builder.Services.AddSingleton<ChatSignal>();
builder.Services.AddSingleton<Markers>();
builder.Services.AddSingleton<InviteService>();
builder.Services.AddSingleton<ChatService>();
builder.Services.AddSingleton<OwnerAccount>();
builder.Services.AddSingleton<LoginThrottle>();
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.Stateless = true) // every call carries its invite, so a restart loses nothing
    .WithTools<McpTools>()
    .WithRequestFilters(filters => filters.AddCallToolFilter(McpTools.WithErrorCodes));

builder.Services.AddDataProtection()
    .SetApplicationName("AIChatko")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(dataDir, "keys")));

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.KebabCaseLower, allowIntegerValues: false)));
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);

builder.Services.AddAuthorization();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.Cookie.Name = "__Host-aichatko";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.ExpireTimeSpan = OwnerAccount.SessionLifetime;
    options.SlidingExpiration = true;
    options.Events.OnRedirectToLogin = context => Errors.Write(context.HttpContext, StatusCodes.Status401Unauthorized, "login_required");
    options.Events.OnValidatePrincipal = context =>
    {
        var session = context.Principal?.FindFirst(OwnerEndpoints.SessionClaim)?.Value;
        if (session is null || !context.HttpContext.RequestServices.GetRequiredService<OwnerAccount>().TouchSession(session)) context.RejectPrincipal();
        return Task.CompletedTask;
    };
});

var app = builder.Build();
app.UseErrorCodes();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.MapOwner();
app.MapAi();
app.MapMcp("/mcp");
app.Services.GetRequiredService<Database>(); // fail at startup, not at the first request, if storage is unusable
app.Run();
return 0;

Database OpenDatabase()
{
    Directory.CreateDirectory(dataDir);
    return new Database(Path.Combine(dataDir, "aichatko.db"));
}
