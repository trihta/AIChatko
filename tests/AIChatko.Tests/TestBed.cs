using AIChatko.Chat;
using AIChatko.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Time.Testing;

namespace AIChatko.Tests;

/// <summary>The real services on a temporary database with a clock the test controls.</summary>
public sealed class TestBed : IDisposable
{
    public TempDir Dir { get; } = new();
    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
    public Database Db { get; private set; } = null!;
    public Settings Settings { get; private set; } = null!;
    public ChatSignal Signal { get; private set; } = null!;
    public InviteService Invites { get; private set; } = null!;
    public ChatService Chats { get; private set; } = null!;

    /// <summary>Runs once, after an AI's messages were read from the database and before the read returns.</summary>
    public Action? DuringNextRead { get; set; }

    public TestBed() => Restart();

    /// <summary>Builds everything again from the files on disk, as a restarted app would.</summary>
    public void Restart()
    {
        Db = new Database(Dir.File("test.db"));
        Settings = new Settings(Db);
        Signal = new ChatSignal();
        Invites = new InviteService(Db, Settings, Signal, Clock);
        var keys = DataProtectionProvider.Create(new DirectoryInfo(Dir.File("keys")));
        Chats = new ChatService(Db, Settings, new Markers(new HookedProtection(keys, () => { var hook = DuringNextRead; DuringNextRead = null; hook?.Invoke(); })), Signal, Clock);
    }

    public Caller Invite(long chatId, string name, Product product = Product.Other, bool seeHistory = true) =>
        Invites.Authenticate(Invites.Create(chatId, name, product, null, seeHistory).Secret);

    public void Dispose() => Dir.Dispose();

    public static string Code(Action action) => Assert.Throws<ChatException>(action).Code;
    public static NewMessage Msg(string text, string? to = null, string? sendId = null) =>
        new(sendId ?? Guid.NewGuid().ToString(), text, to);
}
