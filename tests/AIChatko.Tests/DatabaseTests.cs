using AIChatko.Data;

namespace AIChatko.Tests;

[Trait("Domain", "Storage")]
public class DatabaseTests : IDisposable
{
    private readonly TempDir dir = new();
    public void Dispose() => dir.Dispose();

    [Fact]
    public void Schema_is_created_once_and_survives_reopen()
    {
        using (var c = new Database(dir.File("a.db")).Open())
            c.Exec("INSERT INTO chat(title, mode, created_at) VALUES('T', 0, 1)");
        using var again = new Database(dir.File("a.db")).Open();
        Assert.Equal(1, again.Scalar("SELECT count(*) FROM chat"));
    }

    [Fact]
    public void Foreign_keys_are_enforced()
    {
        using var c = new Database(dir.File("a.db")).Open();
        Assert.ThrowsAny<Exception>(() => c.Exec(
            "INSERT INTO message(id, chat_id, text, send_id, sent_at) VALUES('x', 999, 't', 's', 1)"));
    }

    [Fact]
    public async Task Two_writers_do_not_lose_messages()
    {
        var db = new Database(dir.File("a.db"));
        using (var c = db.Open()) c.Exec("INSERT INTO chat(title, mode, created_at) VALUES('T', 0, 1)");
        await Task.WhenAll(Enumerable.Range(0, 2).Select(t => Task.Run(() =>
        {
            using var c = db.Open();
            for (var i = 0; i < 100; i++)
                c.Exec("INSERT INTO message(id, chat_id, text, send_id, sent_at) VALUES($id, 1, 't', $id, 1)", ("$id", $"{t}-{i}"));
        })));
        using var check = db.Open();
        Assert.Equal(200, check.Scalar("SELECT count(*) FROM message"));
    }

    [Fact]
    public void Version_is_1()
    {
        var output = new StringWriter();
        Assert.Equal(0, Commands.TryRun(["--version"], new StringReader(""), output, () => throw new Exception("no database needed")));
        Assert.Equal("1", output.ToString().Trim());
    }
}
