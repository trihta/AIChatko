using AIChatko.Data;

namespace AIChatko.Chat;

public sealed class Settings(Database database)
{
    public static readonly Limits Defaults = new(PauseAfter: 20, MessageBytes: 32768, SendsPerMinute: 20, InviteDays: 7);

    public Limits Get()
    {
        using var db = database.Open();
        var stored = db.Query("SELECT key, value FROM setting", r => (Key: r.GetString(0), Value: r.GetInt32(1)))
            .ToDictionary(s => s.Key, s => s.Value);
        return new Limits(
            stored.GetValueOrDefault(nameof(Limits.PauseAfter), Defaults.PauseAfter),
            stored.GetValueOrDefault(nameof(Limits.MessageBytes), Defaults.MessageBytes),
            stored.GetValueOrDefault(nameof(Limits.SendsPerMinute), Defaults.SendsPerMinute),
            stored.GetValueOrDefault(nameof(Limits.InviteDays), Defaults.InviteDays));
    }

    public void Save(Limits limits)
    {
        (string Key, int Value, int Min, int Max)[] all =
        [
            (nameof(Limits.PauseAfter), limits.PauseAfter, 1, 500),
            (nameof(Limits.MessageBytes), limits.MessageBytes, 1024, 131072),
            (nameof(Limits.SendsPerMinute), limits.SendsPerMinute, 1, 120),
            (nameof(Limits.InviteDays), limits.InviteDays, 1, 90),
        ];
        if (all.Any(s => s.Value < s.Min || s.Value > s.Max)) throw new ChatException("setting_invalid");

        using var db = database.Open();
        using var transaction = db.BeginTransaction();
        foreach (var (key, value, _, _) in all)
            db.Exec("INSERT INTO setting(key, value) VALUES($key, $value) ON CONFLICT(key) DO UPDATE SET value = $value",
                ("$key", key), ("$value", value));
        transaction.Commit();
    }
}
