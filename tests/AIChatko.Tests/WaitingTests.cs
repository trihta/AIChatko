using AIChatko.Chat;
using static AIChatko.Tests.TestBed;

namespace AIChatko.Tests;

[Trait("Domain", "Chat")]
public class WaitingTests : IDisposable
{
    private static readonly TimeSpan Full = TimeSpan.FromSeconds(25);
    private readonly TestBed bed = new();
    public void Dispose() => bed.Dispose();

    private async Task<Task<MessagePage>> StartWait(Caller ai, string? marker, CancellationToken ct = default, TimeSpan? wait = null)
    {
        var task = Task.Run(() => bed.Chats.WaitAsAi(ai, marker, wait ?? Full, ct));
        for (var i = 0; bed.Signal.Waiting == 0 && !task.IsCompleted; i++)
        {
            Assert.True(i < 1500, "The wait did not start within 15 seconds.");
            await Task.Delay(10);
        }
        await Task.Delay(50);
        return task;
    }

    // The test clock stands still, so a wait can only end because something woke it. The real-time limit
    // is generous because other tests may briefly occupy every pool thread.
    private static Task<T> Soon<T>(Task<T> task) => task.WaitAsync(TimeSpan.FromSeconds(15));

    [Fact]
    public async Task Message_during_a_wait_is_returned_at_once()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        var wait = await StartWait(a, null);
        Assert.False(wait.IsCompleted);
        bed.Chats.SendAsOwner(chat, Msg("hi"));
        Assert.Equal("hi", Assert.Single((await Soon(wait)).Messages).Text);
        Assert.Equal(0, bed.Signal.Waiting);
    }

    [Fact]
    public async Task Quiet_wait_ends_after_25_seconds_with_the_same_marker()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        var marker = bed.Chats.ReadAsAi(a, null).Marker;
        var wait = await StartWait(a, marker, wait: TimeSpan.FromMinutes(10));
        bed.Clock.Advance(TimeSpan.FromSeconds(24));
        await Task.Delay(100);
        Assert.False(wait.IsCompleted);
        bed.Clock.Advance(TimeSpan.FromSeconds(1));
        var page = await Soon(wait);
        Assert.Empty(page.Messages);
        Assert.Equal(marker, page.Marker);
    }

    [Fact]
    public async Task Other_ai_does_not_end_a_private_wait()
    {
        var chat = bed.Chats.CreateChat("P", ChatMode.Private);
        Caller a = bed.Invite(chat, "A"), b = bed.Invite(chat, "B");
        var wait = await StartWait(a, null);
        bed.Chats.SendAsAi(b, Msg("secret"));
        bed.Chats.SendAsOwner(chat, Msg("for B", "B"));
        await Task.Delay(200);
        Assert.False(wait.IsCompleted);
        bed.Chats.SendAsOwner(chat, Msg("for all"));
        Assert.Equal("for all", Assert.Single((await Soon(wait)).Messages).Text);
    }

    [Fact]
    public async Task Own_message_does_not_end_a_wait()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        bed.Chats.SendAsAi(a, Msg("mine"));
        var wait = await StartWait(a, null);
        Assert.False(wait.IsCompleted);
        bed.Chats.SendAsOwner(chat, Msg("reply"));
        Assert.Equal(["mine", "reply"], (await Soon(wait)).Messages.Select(m => m.Text));
    }

    [Fact]
    public async Task Newer_wait_ends_the_older_one()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        var marker = bed.Chats.ReadAsAi(a, null).Marker;
        var older = await StartWait(a, marker);
        var newer = await StartWait(a, marker);
        Assert.Equal("wait_replaced", (await Assert.ThrowsAsync<ChatException>(() => Soon(older))).Code);
        Assert.False(newer.IsCompleted);
        bed.Chats.SendAsOwner(chat, Msg("hi"));
        Assert.Single((await Soon(newer)).Messages);
    }

    [Fact]
    public async Task Revoking_ends_the_wait_with_a_refusal()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        var wait = await StartWait(a, null);
        bed.Invites.Revoke(a.ParticipantId);
        bed.Chats.SendAsOwner(chat, Msg("too late"));
        Assert.Equal("invite_invalid", (await Assert.ThrowsAsync<ChatException>(() => Soon(wait))).Code);
    }

    [Fact]
    public async Task Disconnected_client_leaves_nothing_waiting()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        using var cancel = new CancellationTokenSource();
        var wait = await StartWait(bed.Invite(chat, "A"), null, cancel.Token);
        Assert.Equal(1, bed.Signal.Waiting);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Soon(wait));
        Assert.Equal(0, bed.Signal.Waiting);
    }

    [Fact]
    public async Task Zero_wait_answers_immediately()
    {
        var a = bed.Invite(bed.Chats.CreateChat("S", ChatMode.Shared), "A");
        Assert.Empty((await Soon(bed.Chats.WaitAsAi(a, null, TimeSpan.Zero, default))).Messages);
    }

    [Fact]
    public async Task Message_from_another_ai_ends_a_shared_wait()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        Caller a = bed.Invite(chat, "A"), b = bed.Invite(chat, "B");
        var wait = await StartWait(a, null);
        bed.Chats.SendAsAi(b, Msg("from B"));
        Assert.Equal("from B", Assert.Single((await Soon(wait)).Messages).Text);
    }

    [Fact]
    public async Task Invite_that_expires_during_a_wait_is_refused()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        bed.Clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromSeconds(5));
        var wait = await StartWait(a, null);
        bed.Clock.Advance(TimeSpan.FromSeconds(6));
        bed.Chats.SendAsOwner(chat, Msg("too late"));
        Assert.Equal("invite_invalid", (await Assert.ThrowsAsync<ChatException>(() => Soon(wait))).Code);
        Assert.Equal("invite_invalid", Code(() => bed.Chats.SendAsAi(a, Msg("x"))));
    }

    [Fact]
    public async Task Deleting_the_chat_ends_the_wait()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var wait = await StartWait(bed.Invite(chat, "A"), null);
        bed.Chats.DeleteChat(chat);
        Assert.Equal("invite_invalid", (await Assert.ThrowsAsync<ChatException>(() => Soon(wait))).Code);
    }

    [Fact]
    public async Task Message_that_arrives_between_reading_and_waiting_is_not_missed()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        bed.DuringNextRead = () => bed.Chats.SendAsOwner(chat, Msg("just in time"));
        var page = await Soon(bed.Chats.WaitAsAi(a, null, Full, default)); // the clock stands still, so a missed wake-up never ends
        Assert.Equal("just in time", Assert.Single(page.Messages).Text);
    }

    [Fact]
    public async Task Replaced_wait_does_not_deliver_a_page_it_has_already_read()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        bed.Chats.SendAsOwner(chat, Msg("once"));
        Task<MessagePage>? newer = null;
        bed.DuringNextRead = () => newer = bed.Chats.WaitAsAi(a, null, Full, default);
        var older = await Assert.ThrowsAsync<ChatException>(() => Soon(bed.Chats.WaitAsAi(a, null, Full, default)));
        Assert.Equal("wait_replaced", older.Code);
        Assert.Equal("once", Assert.Single((await Soon(newer!)).Messages).Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Expiry_is_noticed_at_the_same_moment_with_and_without_hidden_messages(bool hiddenTraffic)
    {
        var chat = bed.Chats.CreateChat("P", ChatMode.Private);
        var a = bed.Invites.Authenticate(bed.Invites.Create(chat, "A", Product.Other, TimeSpan.FromDays(1), true).Secret);
        var b = bed.Invite(chat, "B");
        bed.Clock.Advance(TimeSpan.FromDays(1) - TimeSpan.FromSeconds(5));
        var wait = await StartWait(a, null);
        bed.Clock.Advance(TimeSpan.FromSeconds(4));
        if (hiddenTraffic) bed.Chats.SendAsAi(b, Msg("hidden"));
        await Task.Delay(200);
        Assert.False(wait.IsCompleted);
        bed.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("invite_invalid", (await Assert.ThrowsAsync<ChatException>(() => Soon(wait))).Code);
    }

    [Fact]
    public async Task Message_sent_after_revoking_is_never_delivered_even_if_a_read_is_under_way()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        bed.Chats.SendAsOwner(chat, Msg("before"));
        bed.DuringNextRead = () => { bed.Invites.Revoke(a.ParticipantId); bed.Chats.SendAsOwner(chat, Msg("after")); };
        Assert.Equal("before", Assert.Single((await Soon(bed.Chats.WaitAsAi(a, null, Full, default))).Messages).Text);
        Assert.Equal("invite_invalid", Code(() => bed.Chats.ReadAsAi(a, null)));
    }
}
