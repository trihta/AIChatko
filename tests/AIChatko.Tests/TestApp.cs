using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AIChatko.Data;
using AIChatko.Owner;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace AIChatko.Tests;

/// <summary>The whole app over in-memory HTTP, with captured logs.</summary>
public sealed class TestApp : WebApplicationFactory<Program>
{
    public const string Password = "correct horse battery";
    public const string Origin = "https://localhost";
    public TempDir Dir { get; } = new();
    public LogCapture Logs { get; } = new();
    public FakeTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("DataDir", Dir.Path);
        builder.ConfigureLogging(l => l.AddProvider(Logs));
        builder.ConfigureServices(s =>
        {
            s.Replace(ServiceDescriptor.Singleton<TimeProvider>(Clock));
            s.AddSingleton<IStartupFilter, FakeAddress>();
        });
    }

    public TestApp()
    {
        Services.GetRequiredService<OwnerAccount>().Create("tilen", Password);
    }

    public HttpClient Anonymous(string? origin = Origin)
    {
        var client = CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        if (origin is not null) client.DefaultRequestHeaders.Add("Origin", origin);
        return client;
    }

    public async Task<HttpClient> LoggedIn()
    {
        var client = Anonymous();
        (await client.PostAsJsonAsync("/api/owner/login", new { name = "tilen", password = Password })).EnsureSuccessStatusCode();
        return client;
    }

    public HttpClient Ai(string secret)
    {
        var client = Anonymous(null);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        return client;
    }

    public long Rows(string sql)
    {
        using var db = Services.GetRequiredService<Database>().Open();
        return db.Scalar(sql);
    }

    /// <summary>Every row and column of every table, to prove that something changed nothing.</summary>
    public string Snapshot()
    {
        using var db = Services.GetRequiredService<Database>().Open();
        var tables = db.Query("SELECT name FROM sqlite_master WHERE type = 'table' ORDER BY name", r => r.GetString(0));
        return string.Join("\n", tables.SelectMany(table => db.Query($"SELECT * FROM {table} ORDER BY 1", r => table + ": " + string.Join("|",
            Enumerable.Range(0, r.FieldCount).Select(i => r.IsDBNull(i) ? "null" : r.GetValue(i) is byte[] b ? Convert.ToHexString(b) : r.GetValue(i))))));
    }

    protected override void Dispose(bool disposing) { base.Dispose(disposing); Dir.Dispose(); }

    private sealed class FakeAddress : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use(async (context, following) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers["X-Test-Address"].FirstOrDefault() ?? "192.0.2.1");
                await following();
            });
            next(app);
        };
    }
}

public sealed class LogCapture : ILoggerProvider, ISupportExternalScope
{
    private readonly ConcurrentQueue<string> lines = new();
    private IExternalScopeProvider scopes = new LoggerExternalScopeProvider();
    public string All => string.Join("\n", lines);
    public void SetScopeProvider(IExternalScopeProvider provider) => scopes = provider;
    public ILogger CreateLogger(string category) => new Logger(this);
    public void Dispose() { }

    private sealed class Logger(LogCapture owner) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => owner.scopes.Push(state);
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> format)
        {
            owner.lines.Enqueue(format(state, error) + error);
            owner.scopes.ForEachScope((scope, _) => owner.lines.Enqueue(scope is IEnumerable<KeyValuePair<string, object?>> values
                ? string.Join(",", values) : $"{scope}"), 0);
        }
    }
}

public static class HttpTestExtensions
{
    public static async Task<JsonElement> Json(this HttpResponseMessage response, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"{(int)response.StatusCode}: {body}");
        return JsonDocument.Parse(body.Length == 0 ? "{}" : body).RootElement;
    }

    public static async Task<JsonElement> Json(this Task<HttpResponseMessage> response, HttpStatusCode expected = HttpStatusCode.OK) =>
        await (await response).Json(expected);

    public static string Text(this JsonElement element, string name) => element.GetProperty(name).GetString()!;
}
