using AIChatko.Chat;
using AIChatko.Owner;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace AIChatko.Tests;

[Collection("Browser server")]
[Trait("Domain", "Web")]
public class LiveBrowserTests
{
    internal static async Task Run(Func<IPage, ChatService, Caller, InviteService, Task> test)
    {
        using var dir = new TempDir();
        await using var server = BrowserServer.Start(dir.Path);
        using var client = server.CreateClient();
        server.Services.GetRequiredService<OwnerAccount>().Create("owner", TestApp.Password);
        var chats = server.Services.GetRequiredService<ChatService>();
        var invites = server.Services.GetRequiredService<InviteService>();
        var id = chats.CreateChat("Design", ChatMode.Private);
        var ai = invites.Authenticate(invites.Create(id, "Atlas", Product.Other, null, true).Secret);
        using var driver = await Playwright.CreateAsync();
        await using var browser = await driver.Chromium.LaunchAsync(new() { Channel = "chrome" });
        await using var context = await browser.NewContextAsync();
        var page = await context.NewPageAsync();
        var unexpected = new System.Collections.Concurrent.ConcurrentQueue<string>();
        page.PageError += (_, _) => unexpected.Enqueue("page error");
        page.Request += (_, request) =>
        {
            if (new Uri(request.Url).Authority != client.BaseAddress!.Authority) unexpected.Enqueue("external fetch");
        };
        page.SetDefaultTimeout(10000);
        await page.GotoAsync(client.BaseAddress!.AbsoluteUri);
        await page.FillAsync("#username", "owner");
        await page.FillAsync("#password", TestApp.Password);
        await page.PressAsync("#password", "Enter");
        await Assertions.Expect(page.Locator("#live")).ToHaveTextAsync("Live");
        await page.Locator("#participants button").WaitForAsync();
        await test(page, chats, ai, invites);
        Assert.Empty(unexpected);
    }

    [Fact]
    public Task Silent_connect_attempt_is_closed_after_two_missed_beats() => Run(async (page, _, _, _) =>
    {
        await page.Clock.InstallAsync();
        await page.EvaluateAsync("""
            () => {
                const real = window.fetch
                window.started = window.finished = 0
                window.fetch = async (...args) => {
                    window.started++
                    const response = await real(...args)
                    const read = response.text.bind(response)
                    response.text = async () => {
                        const text = await read()
                        window.finished++
                        return text
                    }
                    return response
                }
                window.streams = []
                window.EventSource = class extends EventTarget {
                    static OPEN = 1
                    readyState = 0
                    constructor() { super(); window.streams.push(this) }
                    close() { this.readyState = 2 }
                }
                window.dispatchEvent(new Event('online'))
            }
            """);
        // Chats, details and history must finish, or their own 15-second limit would close the stream.
        await page.WaitForFunctionAsync("() => window.finished >= 3 && window.finished === window.started");
        await page.Clock.FastForwardAsync(20000);
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.streams[0].readyState"));
        await page.Clock.FastForwardAsync(11000);
        Assert.Equal(2, await page.EvaluateAsync<int>("() => window.streams[0].readyState"));
        await Assertions.Expect(page.Locator("#live")).ToHaveTextAsync("Reconnecting…");
    });

    [Fact]
    public Task Invalid_current_password_keeps_session_and_draft() => Run(async (page, _, _, _) =>
    {
        await page.FillAsync("#draft", "local draft");
        await page.ClickAsync("#settings");
        await page.FillAsync("#current", "incorrect synthetic password");
        await page.FillAsync("#replacement", "another synthetic password");
        await page.ClickAsync("#changePassword button");
        await Assertions.Expect(page.Locator("#preferences #error")).ToContainTextAsync("login invalid");
        await page.Keyboard.PressAsync("Escape");
        await Assertions.Expect(page.Locator("#draft")).ToHaveValueAsync("local draft");
    });

    [Fact]
    public Task Logged_out_session_clears_another_tab() => Run(async (page, chats, ai, _) =>
    {
        chats.SendAsOwner(ai.ChatId, TestBed.Msg("private history"));
        await page.Locator("#messages article").WaitForAsync();
        var second = await page.Context.NewPageAsync();
        await second.GotoAsync(page.Url);
        await second.Locator("#messages article").WaitForAsync();
        await page.ClickAsync("#logout");
        await second.EvaluateAsync("() => document.dispatchEvent(new Event('visibilitychange'))");
        await Assertions.Expect(second.Locator("#username")).ToBeVisibleAsync();
        await Assertions.Expect(second.Locator("#messages article")).ToHaveCountAsync(0);
    });

    [Fact]
    public Task Heartbeats_keep_idle_stream_open_without_refreshing_session() => Run(async (page, _, _, _) =>
    {
        await page.Clock.InstallAsync();
        await page.EvaluateAsync("""
            () => {
                const real = window.fetch
                window.reads = 0
                window.fetch = (...args) => { window.reads++; return real(...args) }
                window.opened = 0
                window.EventSource = class extends EventTarget {
                    static OPEN = 1
                    readyState = 1
                    constructor() {
                        super()
                        window.opened++
                        window.stream = this
                        queueMicrotask(() => this.onmessage?.())
                    }
                    close() { this.readyState = 2 }
                }
                window.dispatchEvent(new Event('online'))
            }
            """);
        await Assertions.Expect(page.Locator("#live")).ToHaveTextAsync("Live");
        var reads = await page.EvaluateAsync<int>("() => window.reads");
        for (int i = 0; i < 4; i++)
        {
            await page.Clock.FastForwardAsync(15000);
            await page.EvaluateAsync("() => window.stream.dispatchEvent(new Event('heartbeat'))");
        }
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.opened"));
        Assert.Equal(reads, await page.EvaluateAsync<int>("() => window.reads"));
        await Assertions.Expect(page.Locator("#live")).ToHaveTextAsync("Live");
    });

    [Fact]
    public Task Stale_history_cannot_overwrite_another_chat() => Run(async (page, chats, ai, _) =>
    {
        chats.SendAsOwner(ai.ChatId, TestBed.Msg("initial"));
        await page.GetByText("initial", new() { Exact = true }).WaitForAsync();
        var other = chats.CreateChat("Other", ChatMode.Shared);
        chats.SendAsOwner(other, TestBed.Msg("other only"));
        await page.EvaluateAsync("""
            () => {
                const real = window.fetch
                window.fetch = async (...args) => {
                    const response = await real(...args)
                    if (args[0].endsWith('/history')) {
                        window.fetch = real
                        await new Promise(resolve => window.resumeHistory = resolve)
                    }
                    return response
                }
            }
            """);
        await page.Locator("#list button").Filter(new() { HasText = "Other" }).ClickAsync();
        await page.WaitForFunctionAsync("() => !!window.resumeHistory");
        await page.Locator("#list button").Filter(new() { HasText = "Design" }).ClickAsync();
        await page.EvaluateAsync("() => window.resumeHistory()");
        chats.SendAsOwner(ai.ChatId, TestBed.Msg("current only"));
        await Assertions.Expect(page.Locator("#messages")).ToContainTextAsync("current only");
        await Assertions.Expect(page.Locator("#messages")).Not.ToContainTextAsync("other only");
    });

    [Fact]
    public Task Visibility_interrupts_capped_backoff_without_replaying_writes() => Run(async (page, _, _, _) =>
    {
        await page.Clock.InstallAsync();
        await page.EvaluateAsync("""
            () => {
                const real = window.fetch
                window.attempts = 0
                window.writes = 0
                window.fetch = async (path, options) => {
                    if (options.method !== 'GET') window.writes++
                    if (path === '/api/owner/chats') window.attempts++
                    if (!window.restored) throw new TypeError('offline')
                    return real(path, options)
                }
                window.dispatchEvent(new Event('online'))
            }
            """);
        // Let each attempt settle before moving the clock again. The exact count is asserted below.
        var expected = 1;
        await page.WaitForFunctionAsync("count => window.attempts >= count", expected);
        foreach (var seconds in new[] { 2, 4, 8, 16 })
        {
            await page.Clock.FastForwardAsync(seconds * 1000 + 5);
            await page.WaitForFunctionAsync("count => window.attempts >= count", ++expected);
        }
        Assert.Equal(5, await page.EvaluateAsync<int>("() => window.attempts"));
        await page.EvaluateAsync("""
            () => {
                window.restored = true
                document.dispatchEvent(new Event('visibilitychange'))
                document.dispatchEvent(new Event('visibilitychange'))
            }
            """);
        await Assertions.Expect(page.Locator("#live")).ToHaveTextAsync("Live");
        Assert.Equal(0, await page.EvaluateAsync<int>("() => window.writes"));
    });

    [Fact]
    public Task Stalled_response_body_is_aborted() => Run(async (page, _, _, _) =>
    {
        await page.Clock.InstallAsync();
        await page.EvaluateAsync("""
            () => {
                window.fetch = async (_, options) => ({
                    ok:true,
                    text:() => new Promise((resolve,reject) => {
                        window.readStarted = true
                        options.signal?.addEventListener('abort', () => {
                            window.aborted = true
                            reject(new Error('timeout'))
                        })
                    })
                })
                window.dispatchEvent(new Event('online'))
            }
            """);
        await page.WaitForFunctionAsync("() => window.readStarted");
        await page.Clock.FastForwardAsync(16000);
        Assert.True(await page.EvaluateAsync<bool>("() => !!window.aborted"));
    });

    [Fact]
    public Task Large_plain_and_dense_messages_stay_literal_and_bounded() => Run(async (page, chats, ai, _) =>
    {
        var lines = "x" + new string('\n', 32767);
        var dense = string.Concat(Enumerable.Repeat("**x** ", 800));
        chats.SendAsAi(ai, TestBed.Msg(lines));
        chats.SendAsAi(ai, TestBed.Msg(dense));
        var articles = page.Locator("#messages article");
        await Assertions.Expect(articles).ToHaveCountAsync(2);
        Assert.True(await articles.First.Locator("*").CountAsync() < 10);
        Assert.True(await articles.Last.Locator("*").CountAsync() <= 500);
        Assert.EndsWith(lines, await articles.First.TextContentAsync());
        Assert.EndsWith(dense, await articles.Last.TextContentAsync());
        for (int i = 2; i < 20; i++) chats.SendAsAi(ai, TestBed.Msg(lines));
        await Assertions.Expect(articles).ToHaveCountAsync(20);
        Assert.True(await articles.Locator("*").CountAsync() < 200);
    });

    [Fact]
    public Task Large_chat_opens_at_latest_page_and_can_go_back_and_forward() => Run(async (page, chats, ai, _) =>
    {
        var other = chats.CreateChat("History", ChatMode.Shared);
        for (int i = 0; i < 205; i++) chats.SendAsOwner(other, TestBed.Msg("row " + i));
        await page.Locator("#list button").Filter(new() { HasText = "History" }).ClickAsync();
        await page.GetByText("row 204", new() { Exact = true }).WaitForAsync();
        var rows = page.Locator("#messages article");
        Assert.Equal(50, await rows.CountAsync());
        await Assertions.Expect(rows.First).ToContainTextAsync("row 155");
        for (int i = 0; i < 4; i++)
        {
            await page.ClickAsync("#older");
            await Assertions.Expect(page.Locator("#older")).ToBeEnabledAsync();
        }
        await Assertions.Expect(rows.First).ToContainTextAsync("row 0");
        Assert.True(await rows.CountAsync() <= 150);
        chats.SendAsOwner(other, TestBed.Msg("fresh reply"));
        await page.ClickAsync("#newer");
        await Assertions.Expect(rows.First).Not.ToContainTextAsync("row 0");
        await page.ClickAsync("#jump");
        await Assertions.Expect(rows.Last).ToContainTextAsync("fresh reply");
        Assert.True(await rows.CountAsync() <= 150);
    });

    [Fact]
    public Task Silent_open_stream_expires_without_a_native_error() => Run(async (page, _, _, _) =>
    {
        await page.Clock.InstallAsync();
        // Only the first stream opens, so a later retry cannot restore Live before the assertion.
        await page.EvaluateAsync("""
            () => {
                window.streams = []
                window.EventSource = class {
                    static OPEN = 1
                    readyState = 0
                    constructor() {
                        if (window.streams.push(this) > 1) return
                        this.readyState = 1
                        queueMicrotask(() => this.onmessage?.({data:'sync'}))
                    }
                    addEventListener() {}
                    close() { this.readyState = 2 }
                }
                window.dispatchEvent(new Event('online'))
            }
            """);
        // Live means that every read has finished, so only the missing heartbeats can end this stream.
        await Assertions.Expect(page.Locator("#live")).ToHaveTextAsync("Live");
        await page.Clock.FastForwardAsync(20000);
        await Assertions.Expect(page.Locator("#live")).ToHaveTextAsync("Live");
        Assert.Equal(1, await page.EvaluateAsync<int>("() => window.streams[0].readyState"));
        await page.Clock.FastForwardAsync(11000);
        await Assertions.Expect(page.Locator("#live")).ToHaveTextAsync("Reconnecting…");
        Assert.Equal(2, await page.EvaluateAsync<int>("() => window.streams[0].readyState"));
    });

    [Fact]
    public Task Selecting_chat_interrupts_backoff() => Run(async (page, chats, ai, _) =>
    {
        var other = chats.CreateChat("Recovered", ChatMode.Shared);
        chats.SendAsOwner(other, TestBed.Msg("back online"));
        var button = page.Locator("#list button").Filter(new() { HasText = "Recovered" });
        await button.WaitForAsync();
        await page.EvaluateAsync("""
            () => {
                const real = window.fetch
                window.fetch = async () => { throw new TypeError('offline') }
                window.restoreNetwork = () => { window.fetch = real }
                window.dispatchEvent(new Event('online'))
            }
            """);
        await Assertions.Expect(page.Locator("#live")).ToHaveTextAsync("Reconnecting…");
        await page.EvaluateAsync("() => window.restoreNetwork()");
        await button.ClickAsync();
        await Assertions.Expect(page.Locator("#messages")).ToContainTextAsync("back online", new() { Timeout = 1200 });
    });

    [Fact]
    public Task Phone_drawer_dismisses_outside_when_empty() => Run(async (page, chats, ai, _) =>
    {
        chats.DeleteChat(ai.ChatId);
        await page.Locator("#empty").WaitForAsync();
        await page.SetViewportSizeAsync(390, 740);
        await page.ClickAsync("#menu");
        await page.ClickAsync("#closeMenu");
        await Assertions.Expect(page.Locator("#menu")).ToBeFocusedAsync();
        await page.ClickAsync("#menu");
        await page.Mouse.ClickAsync(370, 300);
        await Assertions.Expect(page.Locator("#menu")).ToBeFocusedAsync(new() { Timeout = 1200 });
    });

    [Fact]
    public Task Inactive_AI_does_not_keep_pause_banner() => Run(async (page, chats, ai, _) =>
    {
        chats.SetPause(ai.ChatId, 1);
        chats.SendAsAi(ai, TestBed.Msg("last reply"));
        await page.Locator("#paused").WaitForAsync();
        await page.ClickAsync("#participants button");
        await page.ClickAsync("#agree");
        await page.GetByText("Renew link", new() { Exact = true }).WaitForAsync();
        await Assertions.Expect(page.Locator("#paused")).ToBeHiddenAsync(new() { Timeout = 1200 });
    });

    [Fact]
    public Task Manual_scroll_to_end_hides_jump() => Run(async (page, chats, ai, _) =>
    {
        chats.SendAsOwner(ai.ChatId, TestBed.Msg("top" + new string('\n', 80) + "bottom"));
        var log = page.Locator("#messages");
        await log.Locator("article").WaitForAsync();
        await log.EvaluateAsync("el => el.scrollTop = 0");
        chats.SendAsAi(ai, TestBed.Msg("new"));
        await page.Locator("#jump").WaitForAsync();
        await log.EvaluateAsync("el => el.scrollTop = el.scrollHeight");
        await Assertions.Expect(page.Locator("#jump")).ToBeHiddenAsync(new() { Timeout = 1200 });
    });

    [Fact]
    public async Task Browser_servers_use_distinct_ephemeral_ports()
    {
        using var occupied = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 5000);
        try { occupied.Start(); }
        catch (System.Net.Sockets.SocketException e) when (e.SocketErrorCode == System.Net.Sockets.SocketError.AddressAlreadyInUse) { }
        using var a = new TempDir();
        using var b = new TempDir();
        await using var first = BrowserServer.Start(a.Path);
        await using var second = BrowserServer.Start(b.Path);
        using var one = first.CreateClient();
        using var two = second.CreateClient();
        Assert.NotEqual(one.BaseAddress, two.BaseAddress);
        foreach (var address in new[] { one.BaseAddress!, two.BaseAddress! })
        {
            Assert.True(address.IsLoopback);
            Assert.InRange(address.Port, 1, 65535);
            Assert.NotEqual(5000, address.Port);
        }
    }

    [Fact]
    public Task Stable_controls_during_live_messages() => Run(async (page, chats, ai, invites) =>
    {
        async Task Reply(string text)
        {
            chats.SendAsAi(ai, TestBed.Msg(text));
            await page.GetByText(text, new() { Exact = true }).WaitForAsync();
        }
        foreach (var target in new[] { "#list button", "#participants button", "#participants summary" })
        {
            await page.FocusAsync(target);
            await Reply("checking " + target);
            await Assertions.Expect(page.Locator(target)).ToBeFocusedAsync();
        }
        await page.ClickAsync("#participants button");
        await Reply("behind dialog");
        await page.ClickAsync("#cancelDelete");
        await Assertions.Expect(page.Locator("#participants button")).ToBeFocusedAsync();
        await page.SelectOptionAsync("#to", "Atlas");
        await page.FocusAsync("#to");
        await page.EvaluateAsync("() => { window.savedOption = document.querySelector('#to option:checked') }");
        invites.Create(ai.ChatId, "Birch", Product.Other, null, true);
        await Reply("recipient change");
        Assert.True(await page.EvaluateAsync<bool>("() => savedOption === document.querySelector('#to option:checked')"));
        Assert.Equal(2, await page.Locator("#to option").CountAsync());
        await page.FocusAsync("#draft");
        await Assertions.Expect(page.Locator("#to option")).ToHaveCountAsync(3);
        Assert.Equal("Atlas", await page.InputValueAsync("#to"));
    });

    [Fact]
    public Task Drawers_receive_and_return_focus() => Run(async (page, _, _, _) =>
    {
        await page.SetViewportSizeAsync(375, 740);
        foreach (var (trigger, drawer) in new[] { ("#menu", "#sidebar"), ("#people", "#panel") })
        {
            await page.ClickAsync(trigger);
            Assert.True(await page.Locator(drawer).EvaluateAsync<bool>("el => el.contains(document.activeElement)"));
            await page.Keyboard.PressAsync("Escape");
            await Assertions.Expect(page.Locator(trigger)).ToBeFocusedAsync();
        }
    });

    [Fact]
    public Task Outage_has_one_bounded_retry_schedule() => Run(async (page, _, _, _) =>
    {
        // Simulate simultaneous stream and HTTP failures. Advance only page retry timers,
        // leaving Playwright and the server clock alone. Count calls at the fetch boundary.
        var attempts = await page.EvaluateAsync<int[]>("""
            async () => {
                let now = 0, serial = 0
                const jobs = new Map(), requests = []
                const original = { fetch, EventSource, setTimeout, clearTimeout }
                window.setTimeout = (fn, delay) => {
                    jobs.set(++serial, { fn, at: now + delay })
                    return serial
                }
                window.clearTimeout = id => jobs.delete(id)
                window.fetch = async path => {
                    if (path === '/api/owner/chats') requests.push(now)
                    throw new TypeError('simulated outage')
                }
                window.EventSource = class {
                    static CLOSED = 2
                    readyState = 2
                    constructor() { queueMicrotask(() => this.onerror?.()) }
                    close() {}
                }
                try {
                    window.dispatchEvent(new Event('online'))
                    for (let i = 0; i < 100; ++i) {
                        await new Promise(resolve => original.setTimeout.call(window, resolve, 0))
                        const next = [...jobs].sort((a,b) => a[1].at - b[1].at)[0]
                        if (!next || next[1].at > 91000) break
                        jobs.delete(next[0])
                        now = next[1].at
                        next[1].fn()
                    }
                    return requests
                } finally {
                    Object.assign(window, original)
                    window.dispatchEvent(new Event('online'))
                }
            }
            """);
        Assert.Equal(new[] { 0, 2000, 6000, 14000, 30000, 60000, 90000 }, attempts);
        await Assertions.Expect(page.Locator("#live")).ToHaveTextAsync("Live");
    });
}

internal static class BrowserServer
{
    internal static WebApplicationFactory<Program> Start(string path)
    {
        var server = new WebApplicationFactory<Program>().WithWebHostBuilder(
            builder => builder.UseSetting("DataDir", path).UseUrls("http://127.0.0.1:0"));
        server.UseKestrel(0);
        return server;
    }
}
