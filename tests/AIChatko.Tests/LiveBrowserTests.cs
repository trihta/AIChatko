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
        var page = await browser.NewPageAsync();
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
