using AIChatko.Chat;
using static AIChatko.Tests.TestBed;

namespace AIChatko.Tests;

[Trait("Domain", "Chat")]
public class VisibilityTests : IDisposable
{
    private readonly TestBed bed = new();
    public void Dispose() => bed.Dispose();

    private string[] Texts(Caller ai, string? marker = null) =>
        bed.Chats.ReadAsAi(ai, marker).Messages.Select(m => m.Text).ToArray();

    [Fact]
    public void Shared_chat_shows_everything_to_everyone()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        Caller a = bed.Invite(chat, "A"), b = bed.Invite(chat, "B");
        bed.Chats.SendAsOwner(chat, Msg("hello"));
        bed.Chats.SendAsOwner(chat, Msg("for A", "A"));
        bed.Chats.SendAsAi(a, Msg("from A", "Owner"));
        string[] all = ["hello", "for A", "from A"];
        Assert.Equal(all, Texts(a));
        Assert.Equal(all, Texts(b));
        var page = bed.Chats.ReadAsAi(b, null).Messages;
        Assert.Equal(["Owner", "Owner", "A"], page.Select(m => m.From));
        Assert.Equal([null, "A", "Owner"], page.Select(m => m.To));
        Assert.Equal(all, bed.Chats.ReadAsOwner(chat, 0).Messages.Select(m => m.Text));
    }

    [Fact]
    public void Private_chat_hides_ais_from_each_other()
    {
        var chat = bed.Chats.CreateChat("P", ChatMode.Private);
        Caller a = bed.Invite(chat, "Ana"), b = bed.Invite(chat, "Bor");
        bed.Chats.SendAsOwner(chat, Msg("to all"));
        bed.Chats.SendAsOwner(chat, Msg("only Ana", "ana"));
        bed.Chats.SendAsAi(a, Msg("answer 1"));
        bed.Chats.SendAsAi(b, Msg("answer 2"));
        Assert.Equal(["to all", "only Ana", "answer 1"], Texts(a));
        Assert.Equal(["to all", "answer 2"], Texts(b));
        Assert.DoesNotContain(bed.Chats.ReadAsAi(b, null).Messages, m => m.From == "Ana" || m.To == "Ana");
        Assert.Equal(4, bed.Chats.ReadAsOwner(chat, 0).Messages.Count);
    }

    [Theory]
    [InlineData("Bor")]
    [InlineData("Nobody")]
    [InlineData("Owner")]
    public void Private_chat_refuses_every_recipient_the_same_way(string to)
    {
        var chat = bed.Chats.CreateChat("P", ChatMode.Private);
        var a = bed.Invite(chat, "Ana");
        bed.Invite(chat, "Bor");
        Assert.Equal("recipient_unknown", Code(() => bed.Chats.SendAsAi(a, Msg("x", to))));
    }

    [Fact]
    public void Unknown_revoked_and_other_chat_recipients_are_refused()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        bed.Invite(bed.Chats.CreateChat("Other", ChatMode.Shared), "Elsewhere");
        var gone = bed.Invites.Create(chat, "Gone", Product.Other, null, true);
        bed.Invites.Revoke(gone.ParticipantId);
        foreach (var to in new[] { "Nobody", "Elsewhere", "Gone" })
            Assert.Equal("recipient_unknown", Code(() => bed.Chats.SendAsOwner(chat, Msg("x", to))));
    }

    [Fact]
    public void Markers_belong_to_one_ai_and_reveal_nothing()
    {
        var chat = bed.Chats.CreateChat("P", ChatMode.Private);
        Caller a = bed.Invite(chat, "Ana"), b = bed.Invite(chat, "Bor");
        bed.Chats.SendAsOwner(chat, Msg("x"));
        var marker = bed.Chats.ReadAsAi(a, null).Marker;
        Assert.Empty(Texts(a, marker));
        foreach (var bad in new[] { marker[..^4] + "AAAA", "1", "ž", new string('A', 5000) })
            Assert.Equal("marker_invalid", Code(() => bed.Chats.ReadAsAi(a, bad)));
        Assert.Equal("marker_invalid", Code(() => bed.Chats.ReadAsAi(b, marker)));
    }

    [Fact]
    public void Empty_read_keeps_the_same_marker()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        var marker = bed.Chats.ReadAsAi(a, null).Marker;
        Assert.Equal(marker, bed.Chats.ReadAsAi(a, marker).Marker);
    }

    [Fact]
    public void Ai_without_history_sees_only_later_messages()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        bed.Chats.SendAsOwner(chat, Msg("before"));
        var late = bed.Invite(chat, "Late", seeHistory: false);
        bed.Chats.SendAsOwner(chat, Msg("after"));
        Assert.Equal(["after"], Texts(late));
    }

    [Theory]
    [InlineData(Product.Other, 50)]
    [InlineData(Product.Ollama, 20)]
    public void Long_history_arrives_in_batches(Product product, int batch)
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        for (var i = 0; i <= batch; i++) bed.Chats.SendAsOwner(chat, Msg($"{i}"));
        var a = bed.Invite(chat, "A", product);
        var first = bed.Chats.ReadAsAi(a, null);
        Assert.Equal((batch, true), (first.Messages.Count, first.More));
        var second = bed.Chats.ReadAsAi(a, first.Marker);
        Assert.False(second.More);
        Assert.Equal($"{batch}", Assert.Single(second.Messages).Text);
    }

    [Fact]
    public void Deleting_a_chat_removes_messages_and_invites()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        bed.Chats.SendAsAi(a, Msg("x"));
        bed.Chats.DeleteChat(chat);
        using var c = bed.Db.Open();
        Assert.Equal(0, AIChatko.Data.SqliteExtensions.Scalar(c, "SELECT (SELECT count(*) FROM message) + (SELECT count(*) FROM participant)"));
        Assert.Equal("invite_invalid", Code(() => bed.Chats.ReadAsAi(a, null)));
        Assert.Equal("not_found", Code(() => bed.Chats.DeleteChat(chat)));
        Assert.Equal("not_found", Code(() => bed.Chats.ReadAsOwner(chat, 0)));
        Assert.Equal("not_found", Code(() => bed.Chats.SendAsOwner(chat, Msg("x"))));
    }

    [Fact]
    public void Messages_and_marker_survive_a_restart()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        var a = bed.Invite(chat, "A");
        bed.Chats.SendAsOwner(chat, Msg("one"));
        var marker = bed.Chats.ReadAsAi(a, null).Marker;
        bed.Chats.SendAsOwner(chat, Msg("two"));
        bed.Restart();
        Assert.Equal(["two"], Texts(a, marker));
        Assert.Equal(["one", "two"], Texts(a));
    }

    [Fact]
    public void Titles_are_checked()
    {
        foreach (var title in new[] { "", "  ", new string('x', 101), "a\nb", "a\u2028b" })
            Assert.Equal("title_invalid", Code(() => bed.Chats.CreateChat(title, ChatMode.Shared)));
    }

    [Fact]
    public void Private_chat_does_not_show_whether_a_message_went_to_one_or_all()
    {
        var chat = bed.Chats.CreateChat("P", ChatMode.Private);
        var a = bed.Invite(chat, "Ana");
        bed.Invite(chat, "Bor");
        bed.Chats.SendAsOwner(chat, Msg("all"));
        bed.Chats.SendAsOwner(chat, Msg("one", "Ana"));
        Assert.All(bed.Chats.ReadAsAi(a, null).Messages, m => Assert.Null(m.To));
        Assert.Equal([null, "Ana"], bed.Chats.ReadAsOwner(chat, 0).Messages.Select(m => m.To));
    }

    [Fact]
    public void Private_chat_description_names_no_other_ai()
    {
        var chat = bed.Chats.CreateChat("P", ChatMode.Private);
        var a = bed.Invite(chat, "Ana");
        bed.Invite(chat, "Bor");
        Assert.Empty(bed.Chats.DescribeForAi(a).OtherAis);
    }

    [Fact]
    public void Deleted_text_is_gone_from_the_files()
    {
        var chat = bed.Chats.CreateChat("S", ChatMode.Shared);
        for (var i = 0; i < 50; i++) bed.Chats.SendAsOwner(chat, Msg($"forget-me {i} " + new string('x', 5000)));
        bed.Chats.DeleteChat(chat);
        foreach (var file in Directory.GetFiles(bed.Dir.Path))
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            Assert.DoesNotContain("forget-me", System.Text.Encoding.Latin1.GetString(copy.ToArray()));
        }
    }

    [Theory]
    [InlineData(ChatMode.Private)]
    [InlineData(ChatMode.Shared)]
    public void Owner_cannot_address_a_message_to_the_owner(ChatMode mode)
    {
        var chat = bed.Chats.CreateChat("P", mode);
        Caller a = bed.Invite(chat, "Ana"), b = bed.Invite(chat, "Bor");
        Assert.Equal("recipient_unknown", Code(() => bed.Chats.SendAsOwner(chat, Msg("note to self", "owner"))));
        Assert.Empty(Texts(a));
        Assert.Empty(Texts(b));
    }

    [Fact]
    public void Chat_and_mode_come_from_the_database_not_from_the_caller()
    {
        long secret = bed.Chats.CreateChat("Secret", ChatMode.Private), other = bed.Chats.CreateChat("Other", ChatMode.Shared);
        Caller a = bed.Invite(secret, "Ana"), b = bed.Invite(secret, "Bor"), c = bed.Invite(other, "Cene");
        bed.Chats.SendAsAi(b, Msg("from Bor"));
        foreach (var forged in new[] { a with { Mode = ChatMode.Shared }, c with { ChatId = secret }, c with { ChatId = secret, Mode = ChatMode.Private } })
        {
            Assert.Empty(Texts(forged));
            Assert.DoesNotContain("Bor", bed.Chats.DescribeForAi(forged).OtherAis);
        }
        Assert.Equal("Other", bed.Chats.DescribeForAi(c with { ChatId = secret }).Title);
        Assert.Equal("recipient_unknown", Code(() => bed.Chats.SendAsAi(a with { Mode = ChatMode.Shared }, Msg("x", "Bor"))));
        bed.Chats.SendAsAi(c with { ChatId = secret }, Msg("from Cene"));
        Assert.Equal(["from Bor"], bed.Chats.ReadAsOwner(secret, 0).Messages.Select(m => m.Text));
    }

    [Fact]
    public void Message_marked_for_the_owner_is_hidden_from_private_ais_even_if_it_gets_stored()
    {
        var chat = bed.Chats.CreateChat("P", ChatMode.Private);
        var a = bed.Invite(chat, "Ana");
        using (var db = bed.Db.Open())
            AIChatko.Data.SqliteExtensions.Exec(db,
                "INSERT INTO message(id, chat_id, to_owner, text, send_id, sent_at) VALUES($id, $chat, 1, 'note to self', 's', 1)",
                ("$id", Guid.NewGuid().ToString()), ("$chat", chat));
        Assert.Empty(Texts(a));
    }
}
