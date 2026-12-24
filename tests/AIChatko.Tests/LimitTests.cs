using System.Collections.Concurrent;
using AIChatko.Chat;
using static AIChatko.Tests.TestBed;

namespace AIChatko.Tests;

[Trait("Domain", "Chat")]
public class LimitTests : IDisposable
{
    private readonly TestBed bed = new();
    public void Dispose() => bed.Dispose();

    private void Send(Caller ai, int count)
    {
        for (var i = 0; i < count; i++)
        {
            bed.Chats.SendAsAi(ai, Msg("x"));
            bed.Clock.Advance(TimeSpan.FromSeconds(10));
        }
    }

    [Fact]
    public void Shared_chat_pauses_after_20_ai_messages_in_total()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        Caller a = bed.Invite(chat, "A"), b = bed.Invite(chat, "B");
        Send(a, 10); Send(b, 10);
        Assert.Equal("paused", Code(() => bed.Chats.SendAsAi(a, Msg("21"))));
        bed.Chats.SendAsOwner(chat, Msg("go on"));
        Send(a, 20);
        Assert.Equal("paused", Code(() => bed.Chats.SendAsAi(b, Msg("21"))));
        bed.Chats.Continue(chat);
        Send(b, 1);
    }

    [Fact]
    public void Private_chat_pauses_each_ai_separately()
    {
        var chat = bed.Chats.CreateChat("P", ChatMode.Private);
        Caller a = bed.Invite(chat, "A"), b = bed.Invite(chat, "B");
        Send(a, 20); Send(b, 20);
        Assert.Equal("paused", Code(() => bed.Chats.SendAsAi(a, Msg("21"))));
        bed.Chats.SendAsOwner(chat, Msg("only B", "B"));
        Assert.Equal("paused", Code(() => bed.Chats.SendAsAi(a, Msg("21"))));
        Send(b, 1);
        bed.Chats.SendAsOwner(chat, Msg("everyone"));
        Send(a, 1);
    }

    [Fact]
    public void Size_limit_counts_utf8_bytes()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        bed.Chats.SendAsAi(a, Msg(new string('x', 32768)));
        bed.Chats.SendAsAi(a, Msg(new string('č', 16384)));
        Assert.Equal("message_too_large", Code(() => bed.Chats.SendAsAi(a, Msg(new string('x', 32769)))));
        Assert.Equal("message_too_large", Code(() => bed.Chats.SendAsAi(a, Msg(new string('č', 16384) + "x"))));
        Assert.Equal("message_too_large", Code(() => bed.Chats.SendAsOwner(chat, Msg(new string('x', 32769)))));
        Assert.Equal("message_empty", Code(() => bed.Chats.SendAsAi(a, Msg(" \n"))));
    }

    [Fact]
    public void Rate_limit_allows_20_sends_a_minute()
    {
        bed.Settings.Save(bed.Settings.Get() with { PauseAfter = 500 });
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        Caller a = bed.Invite(chat, "A"), b = bed.Invite(chat, "B");
        for (var i = 0; i < 20; i++) { bed.Chats.SendAsAi(a, Msg("x")); bed.Clock.Advance(TimeSpan.FromSeconds(1)); }
        var error = Assert.Throws<ChatException>(() => bed.Chats.SendAsAi(a, Msg("21")));
        Assert.Equal(("rate_limited", 40), (error.Code, error.RetryAfterSeconds));
        bed.Chats.SendAsAi(b, Msg("not affected"));
        bed.Clock.Advance(TimeSpan.FromSeconds(40));
        bed.Chats.SendAsAi(a, Msg("again"));
    }

    [Fact]
    public void Repeated_send_is_stored_once()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        var first = bed.Chats.SendAsAi(a, Msg("same", sendId: "id-1"));
        Send(a, 19);
        Assert.Equal(first, bed.Chats.SendAsAi(a, Msg("same", sendId: "id-1")));
        Assert.Equal("send_id_reused", Code(() => bed.Chats.SendAsAi(a, Msg("different", sendId: "id-1"))));
        Assert.Equal(20, bed.Chats.ReadAsOwner(chat, 0).Messages.Count);
        var mine = bed.Chats.SendAsOwner(chat, Msg("mine", sendId: "id-1"));
        Assert.Equal(mine, bed.Chats.SendAsOwner(chat, Msg("mine", sendId: "id-1")));
    }

    [Fact]
    public void Send_id_is_required_and_short()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        foreach (var id in new[] { "", new string('i', 65) })
            Assert.Equal("send_id_invalid", Code(() => bed.Chats.SendAsAi(a, Msg("x", sendId: id))));
    }

    [Fact]
    public async Task Parallel_sends_cannot_pass_the_pause_limit()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        Send(a, 19);
        var results = new ConcurrentBag<string>();
        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => Task.Run(() =>
        {
            try { bed.Chats.SendAsAi(a, Msg("x")); results.Add("ok"); }
            catch (ChatException e) { results.Add(e.Code); }
        })));
        Assert.Equal(1, results.Count(r => r == "ok"));
        Assert.Equal(9, results.Count(r => r == "paused"));
    }

    [Fact]
    public async Task Parallel_repeats_of_one_send_store_one_message()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        var ids = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ =>
            Task.Run(() => bed.Chats.SendAsAi(a, Msg("x", sendId: "same")).Id)));
        Assert.Single(ids.Distinct());
        Assert.Single(bed.Chats.ReadAsOwner(chat, 0).Messages);
    }

    [Fact]
    public void Settings_have_defaults_and_ranges()
    {
        var defaults = new Limits(20, 32768, 20, 7);
        Assert.Equal(defaults, bed.Settings.Get());
        foreach (var bad in new[]
        {
            defaults with { PauseAfter = 0 }, defaults with { PauseAfter = 501 },
            defaults with { MessageBytes = 1023 }, defaults with { MessageBytes = 131073 },
            defaults with { SendsPerMinute = 0 }, defaults with { SendsPerMinute = 121 },
            defaults with { InviteDays = 0 }, defaults with { InviteDays = 91 },
        })
            Assert.Equal("setting_invalid", Code(() => bed.Settings.Save(bad)));
        Assert.Equal(defaults, bed.Settings.Get());
        var changed = new Limits(500, 131072, 120, 90);
        bed.Settings.Save(changed);
        bed.Restart();
        Assert.Equal(changed, bed.Settings.Get());
    }

    [Fact]
    public void Repeat_is_recognized_after_the_size_limit_was_lowered()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        var message = Msg(new string('x', 5000), sendId: "big");
        var first = bed.Chats.SendAsAi(a, message);
        bed.Settings.Save(bed.Settings.Get() with { MessageBytes = 1024 });
        Assert.Equal(first, bed.Chats.SendAsAi(a, message));
    }

    [Fact]
    public void Repeat_with_another_recipient_is_refused()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        bed.Invite(chat, "Ana");
        bed.Invite(chat, "Bor");
        bed.Chats.SendAsOwner(chat, Msg("x", "Ana", "id"));
        foreach (var to in new[] { "Bor", null })
            Assert.Equal("send_id_reused", Code(() => bed.Chats.SendAsOwner(chat, Msg("x", to, "id"))));
    }
}
