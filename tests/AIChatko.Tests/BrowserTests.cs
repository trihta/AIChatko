using AIChatko.Chat;
using AIChatko.Owner;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Playwright;

namespace AIChatko.Tests;

[Collection("Browser server")]
[Trait("Domain", "Web")]
public class BrowserTests
{
    [Fact]
    public async Task Invite_and_retry_lost_send_acknowledgement()
    {
        using var dir = new TempDir();
        await using var server = BrowserServer.Start(dir.Path);
        using var client = server.CreateClient();
        server.Services.GetRequiredService<OwnerAccount>().Create("owner", TestApp.Password);
        using var driver = await Playwright.CreateAsync();
        await using var browser = await driver.Chromium.LaunchAsync(new() { Channel = "chrome" });
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 1366, Height = 820 } });
        var unexpected = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var phase = "login";
        page.PageError += (_, error) => unexpected.Enqueue(phase + " " +
            System.Text.RegularExpressions.Regex.Match(error, @"(?:TypeError|ReferenceError|Cannot [a-z ]+|SyntaxError).*?(?:\n|$)").Value.Split("http")[0].Split("/i/")[0]);
        var attempts = new System.Collections.Concurrent.ConcurrentQueue<string>();
        await page.RouteAsync("**/*", async route =>
        {
            var url = new Uri(route.Request.Url);
            if (url.Authority != client.BaseAddress!.Authority)
            {
                unexpected.Enqueue("external fetch");
                await route.AbortAsync();
                return;
            }
            if (route.Request.Method == "POST" && url.AbsolutePath.EndsWith("/messages", StringComparison.Ordinal))
            {
                attempts.Enqueue(route.Request.PostData!);
                if (attempts.Count == 1)
                {
                    // Let the server commit, then drop the acknowledgement before the page sees it.
                    var response = await route.FetchAsync();
                    if (!response.Ok) unexpected.Enqueue("first send failed");
                    await route.AbortAsync();
                    return;
                }
            }
            await route.ContinueAsync();
        });
        page.SetDefaultTimeout(8000);
        var responseHeaders = await page.GotoAsync(client.BaseAddress!.AbsoluteUri, new() { WaitUntil = WaitUntilState.DOMContentLoaded });
        var policy = responseHeaders!.Headers["content-security-policy"].Split(';', StringSplitOptions.TrimEntries);
        Assert.Contains("default-src 'none'", policy);
        Assert.Contains("script-src 'self'", policy);
        Assert.Contains("connect-src 'self'", policy);
        await page.FillAsync("#username", "owner");
        await page.FillAsync("#password", TestApp.Password);
        await page.PressAsync("#password", "Enter");
        await page.ClickAsync("#newChat");
        await page.FillAsync("#title", "Design");
        await page.CheckAsync("#private");
        await page.ClickAsync("#create");
        await page.ClickAsync("#invite");
        await page.FillAsync("#name", "Atlas");
        await page.ClickAsync("#issue");
        await page.WaitForSelectorAsync("#ready[open]");
        var link = await page.InputValueAsync("#link");
        _ = server.Services.GetRequiredService<InviteService>().Authenticate(link.Split('/').Last());
        await page.ClickAsync("#done");
        await Assertions.Expect(page.Locator("#link")).ToHaveValueAsync("");
        await page.SelectOptionAsync("#to", "Atlas");
        await page.FillAsync("#draft", "Question");
        await page.ClickAsync("#send");
        await page.GetByText("Retry", new() { Exact = true }).ClickAsync();
        await Assertions.Expect(page.Locator("#draft")).ToHaveValueAsync("");
        Assert.Equal(2, attempts.Count);
        Assert.Equal(attempts.First(), attempts.Last());
        await page.GetByText("Question", new() { Exact = true }).WaitForAsync();
        Assert.Empty(unexpected);
    }

    [Fact]
    public Task Reported_context_and_untrusted_markdown() => LiveBrowserTests.Run(async (page, chats, ai, _) =>
    {
        chats.Report(ai, new UsageReport(0, null, 80, 100, null, null, null));
        await page.Locator("#participants .warning").WaitForAsync();
        await Assertions.Expect(page.Locator("#participants .warning")).ToContainTextAsync("reported");
        var hostile = "**Reply** <script>alert(1)</script> ![x](https://example.invalid/x)";
        chats.SendAsAi(ai, TestBed.Msg(hostile));
        await page.Locator("#messages strong").Filter(new() { HasText = "Reply" }).First.WaitForAsync();
        Assert.Equal(0, await page.Locator("#messages img, #messages script").CountAsync());
    });

    [Fact]
    public Task Reconnect_across_a_full_forward_batch() => LiveBrowserTests.Run(async (page, chats, ai, _) =>
    {
        chats.SendAsOwner(ai.ChatId, TestBed.Msg("Question"));
        chats.SendAsAi(ai, TestBed.Msg("Reply"));
        await page.GetByText("Reply", new() { Exact = true }).WaitForAsync();
        await page.Context.SetOfflineAsync(true);
        for (int i = 0; i < 201; i++) chats.SendAsOwner(ai.ChatId, TestBed.Msg("Batch " + i));
        await page.Context.SetOfflineAsync(false);
        await page.EvaluateAsync("() => window.dispatchEvent(new Event('online'))");
        await page.GetByText("Batch 200", new() { Exact = true }).WaitForAsync();
        // All 203 messages remain accessible even though they cannot be mounted together.
        var seen = new HashSet<string>();
        for (int step = 0; step < 6; step++)
        {
            var rows = await page.Locator("#messages article > div").AllTextContentsAsync();
            Assert.InRange(rows.Count, 1, 150);
            seen.UnionWith(rows);
            if (await page.Locator("#older").IsHiddenAsync()) break;
            await page.ClickAsync("#older");
            await Assertions.Expect(page.Locator("#older")).ToBeEnabledAsync();
        }
        Assert.Equal(203, seen.Count);
        Assert.Contains("Question", seen);
        Assert.Contains("Reply", seen);
        for (int i = 0; i < 201; i++) Assert.Contains("Batch " + i, seen);
    });

    [Fact]
    public Task Renewal_and_phone_settings_preserve_draft_until_logout() => LiveBrowserTests.Run(async (page, chats, ai, invites) =>
    {
        var old = invites.Create(ai.ChatId, "Birch", Product.Other, null, true);
        chats.SendAsOwner(ai.ChatId, TestBed.Msg("roster changed"));
        await page.Locator("#participants section").Filter(new() { HasText = "Birch" }).Locator("button").ClickAsync();
        await page.ClickAsync("#agree");
        await page.GetByText("Renew link", new() { Exact = true }).ClickAsync();
        await page.ClickAsync("#issue");
        await page.WaitForSelectorAsync("#ready[open]");
        Assert.NotEqual(old.Secret, (await page.InputValueAsync("#link")).Split('/').Last());
        await page.ClickAsync("#done");
        await page.FillAsync("#draft", "Unsent");
        await page.SetViewportSizeAsync(375, 740);
        await page.ClickAsync("#people");
        await page.ClickAsync("#options");
        await page.ClickAsync("#deleteChat");
        await page.ClickAsync("#cancelDelete");
        Assert.Single(chats.ListChats());
        await page.Keyboard.PressAsync("Escape");
        await page.Keyboard.PressAsync("Escape");
        await page.ClickAsync("#menu");
        await page.ClickAsync("#settings");
        Assert.Contains("Version 1", await page.InnerTextAsync("dialog[open]"));
        Assert.True(await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth <= innerWidth"));
        await page.Keyboard.PressAsync("Escape");
        await page.Keyboard.PressAsync("Escape");
        Assert.Equal("Unsent", await page.InputValueAsync("#draft"));
        await page.ClickAsync("#menu");
        await page.ClickAsync("#logout");
        await page.WaitForSelectorAsync("#username");
        Assert.Equal(0, await page.Locator("#messages article").CountAsync());
    });

    [Fact]
    public Task Draft_survives_switch_and_confirmed_delete_clears_two_tabs() => LiveBrowserTests.Run(async (page, chats, ai, _) =>
    {
        await page.FillAsync("#draft", "local draft");
        chats.CreateChat("Other", ChatMode.Shared);
        chats.SendAsOwner(ai.ChatId, TestBed.Msg("list changed"));
        await page.Locator("#list button").Filter(new() { HasText = "Other" }).ClickAsync();
        await Assertions.Expect(page.Locator("#heading")).ToHaveTextAsync("Other");
        Assert.Empty(await page.InputValueAsync("#draft"));
        await page.Locator("#list button").Filter(new() { HasText = "Design" }).ClickAsync();
        await Assertions.Expect(page.Locator("#draft")).ToHaveValueAsync("local draft");
        chats.SendAsOwner(ai.ChatId, TestBed.Msg("delete me"));
        var second = await page.Context.NewPageAsync();
        await second.GotoAsync(page.Url);
        await second.Locator("#list button").Filter(new() { HasText = "Design" }).ClickAsync();
        await second.GetByText("delete me", new() { Exact = true }).WaitForAsync();
        await page.ClickAsync("#options");
        await page.ClickAsync("#deleteChat");
        await page.ClickAsync("#agree");
        foreach (var tab in new[] { page, second })
        {
            await Assertions.Expect(tab.Locator("#heading")).ToHaveTextAsync("Other");
            await Assertions.Expect(tab.Locator("#messages article")).ToHaveCountAsync(0);
        }
        Assert.Single(chats.ListChats());
    });
}
