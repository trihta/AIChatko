using System.Text;
using AIChatko.Chat;
using static AIChatko.Tests.TestBed;

namespace AIChatko.Tests;

[Trait("Domain", "AiAccess")]
public class InviteServiceTests : IDisposable
{
    private readonly TestBed bed = new();
    private readonly long chat;
    public InviteServiceTests() => chat = bed.Chats.CreateChat("Test", ChatMode.Shared);
    public void Dispose() => bed.Dispose();

    [Fact]
    public void Secret_is_long_and_never_stored()
    {
        var secret = bed.Invites.Create(chat, "A", Product.Other, null, true).Secret;
        Assert.Equal(43, secret.Length);
        foreach (var file in Directory.GetFiles(bed.Dir.Path))
        {
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            Assert.DoesNotContain(secret, Encoding.Latin1.GetString(copy.ToArray()));
        }
    }

    [Fact]
    public void Valid_invite_identifies_its_ai()
    {
        var caller = bed.Invite(chat, "Reviewer", Product.Codex);
        Assert.Equal((chat, "Reviewer", ChatMode.Shared, Product.Codex), (caller.ChatId, caller.Name, caller.Mode, caller.Product));
    }

    [Theory]
    [InlineData("")]
    [InlineData("unknown")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void Unknown_secret_is_refused(string secret) =>
        Assert.Equal("invite_invalid", Code(() => bed.Invites.Authenticate(secret)));

    [Fact]
    public void Revoked_invite_is_refused()
    {
        var invite = bed.Invites.Create(chat, "A", Product.Other, null, true);
        bed.Invites.Revoke(invite.ParticipantId);
        Assert.Equal("invite_invalid", Code(() => bed.Invites.Authenticate(invite.Secret)));
    }

    [Fact]
    public void Invite_expires_after_seven_days_by_default()
    {
        var secret = bed.Invites.Create(chat, "A", Product.Other, null, true).Secret;
        bed.Clock.Advance(TimeSpan.FromDays(7) - TimeSpan.FromSeconds(1));
        bed.Invites.Authenticate(secret);
        bed.Clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal("invite_invalid", Code(() => bed.Invites.Authenticate(secret)));
    }

    [Fact]
    public void Names_are_checked()
    {
        bed.Invite(chat, new string('x', 40));
        bed.Invite(chat, "Ana");
        foreach (var name in new[] { "", "   ", new string('y', 41), "owner", "a\nb", "Own\u200Ber", "a\u202Eb", "a\u2028b", "Ana\U000E0042", "Ana\u3164" })
            Assert.Equal("name_invalid", Code(() => bed.Invite(chat, name)));
    }

    [Fact]
    public void Same_name_is_allowed_in_another_chat()
    {
        bed.Invite(chat, "Ana");
        bed.Invite(bed.Chats.CreateChat("Other", ChatMode.Shared), "Ana");
    }

    [Fact]
    public void Missing_chat_or_invite_is_not_found()
    {
        Assert.Equal("not_found", Code(() => bed.Invite(999, "A")));
        Assert.Equal("not_found", Code(() => bed.Invites.Revoke(999)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(91)]
    public void Lifetime_outside_1_to_90_days_is_refused(int days) =>
        Assert.Equal("setting_invalid", Code(() => bed.Invites.Create(chat, "A", Product.Other, TimeSpan.FromDays(days), true)));

    [Fact]
    public void Used_name_has_its_own_code_even_after_revoking()
    {
        var ana = bed.Invite(chat, "Ana");
        Assert.Equal("name_taken", Code(() => bed.Invite(chat, "ANA")));
        bed.Invites.Revoke(ana.ParticipantId);
        Assert.Equal("name_taken", Code(() => bed.Invite(chat, "ANA")));
    }

    [Fact]
    public void Default_lifetime_follows_the_setting()
    {
        bed.Settings.Save(bed.Settings.Get() with { InviteDays = 2 });
        Assert.Equal(bed.Clock.GetUtcNow() + TimeSpan.FromDays(2), bed.Invites.Create(chat, "A", Product.Other, null, true).ExpiresAt);
    }
}
