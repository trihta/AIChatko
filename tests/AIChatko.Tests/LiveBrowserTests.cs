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
    private static async Task Run(Func<IPage, ChatService, Caller, InviteService, Task> test)
    {
        using var dir = new TempDir();
        await using var server = new WebApplicationFactory<Program>().WithWebHostBuilder(
            builder => builder.UseSetting("DataDir", dir.Path));
        server.UseKestrel(0);
        using var client = server.CreateClient();
        server.Services.GetRequiredService<OwnerAccount>().Create("owner", TestApp.Password);
        var chats = server.Services.GetRequiredService<ChatService>();
        var invites = server.Services.GetRequiredService<InviteService>();
        var id = chats.CreateChat("Design", ChatMode.Private);
        var ai = invites.Authenticate(invites.Create(id, "Atlas", Product.Other, null, true).Secret);
        using var driver = await Playwright.CreateAsync();
        await using var browser = await driver.Chromium.LaunchAsync(new() { Channel = "chrome" });
        var page = await browser.NewPageAsync();
        page.SetDefaultTimeout(10000);
        await page.GotoAsync(client.BaseAddress!.AbsoluteUri);
        await page.FillAsync("#username", "owner");
        await page.FillAsync("#password", TestApp.Password);
        await page.PressAsync("#password", "Enter");
        await Assertions.Expect(page.Locator("#live")).ToHaveTextAsync("Live");
        await page.Locator("#participants button").WaitForAsync();
        await test(page, chats, ai, invites);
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
}
