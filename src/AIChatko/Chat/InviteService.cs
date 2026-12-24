using System.Security.Cryptography;
using System.Text;
using AIChatko.Data;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Data.Sqlite;

namespace AIChatko.Chat;

public sealed class InviteService(Database database, Settings settings, ChatSignal signal, TimeProvider clock)
{
    public const string OwnerName = "Owner";

    /// <summary>Creates an AI participant. The secret is returned once; only its hash is stored.</summary>
    public (long ParticipantId, string Secret, DateTimeOffset ExpiresAt) Create(
        long chatId, string name, Product product, TimeSpan? lifetime, bool seeHistory)
    {
        name = name.Trim();
        if (name.Length is 0 or > 40 || Labels.HasInvisible(name) || Same(name, OwnerName)) throw new ChatException("name_invalid");
        var duration = lifetime ?? TimeSpan.FromDays(settings.Get().InviteDays);
        if (duration < TimeSpan.FromDays(1) || duration > TimeSpan.FromDays(90)) throw new ChatException("setting_invalid");

        var secret = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var now = clock.GetUtcNow();
        var expires = now + duration;

        using var db = database.Open();
        using var transaction = db.BeginTransaction();
        if (db.Scalar("SELECT count(*) FROM chat WHERE id = $chat", ("$chat", chatId)) == 0) throw new ChatException("not_found");
        if (db.Query("SELECT name FROM participant WHERE chat_id = $chat", r => r.GetString(0), ("$chat", chatId)).Any(n => Same(n, name)))
            throw new ChatException("name_taken");
        db.Exec("""
            INSERT INTO participant(chat_id, name, product, secret_hash, created_at, expires_at, history_after_seq)
            VALUES($chat, $name, $product, $hash, $now, $expires,
                   CASE WHEN $history THEN 0 ELSE (SELECT ifnull(max(seq), 0) FROM message WHERE chat_id = $chat) END)
            """,
            ("$chat", chatId), ("$name", name), ("$product", (int)product), ("$hash", Hash(secret)),
            ("$now", now.ToUnixTimeMilliseconds()), ("$expires", expires.ToUnixTimeMilliseconds()), ("$history", seeHistory));
        var id = db.Scalar("SELECT last_insert_rowid()");
        transaction.Commit();
        return (id, secret, expires);
    }

    /// <summary>Unknown, expired and revoked invites are refused in exactly the same way.</summary>
    public Caller Authenticate(string secret)
    {
        using var db = database.Open();
        return db.Query("""
            SELECT p.id, p.chat_id, p.name, c.mode, p.product, ifnull(g.generation, 0)
            FROM participant p JOIN chat c ON c.id = p.chat_id
            LEFT JOIN invite_generation g ON g.participant_id = p.id
            WHERE p.secret_hash = $hash AND p.revoked_at IS NULL AND p.expires_at > $now
            """,
            ReadCaller,
            ("$hash", Hash(secret)), ("$now", clock.GetUtcNow().ToUnixTimeMilliseconds()))
            .SingleOrDefault() ?? throw new ChatException("invite_invalid");
    }

    public (string Secret, DateTimeOffset ExpiresAt) Renew(long id, int? days)
    {
        var duration = days ?? settings.Get().InviteDays;
        if (duration is < 1 or > 90) throw new ChatException("setting_invalid");
        var secret = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        using var db = database.Open();
        using var transaction = db.BeginTransaction();
        var now = clock.GetUtcNow();
        var expires = now.AddDays(duration);
        var chat = db.Scalar("SELECT chat_id FROM participant WHERE id=$id", ("$id", id));
        if (chat == 0) throw new ChatException("not_found");
        if (db.Exec("""
            UPDATE participant SET secret_hash=$hash, expires_at=$expires, revoked_at=NULL
            WHERE id=$id AND (revoked_at IS NOT NULL OR expires_at <= $now)
            """, ("$hash", Hash(secret)), ("$expires", expires.ToUnixTimeMilliseconds()),
            ("$id", id), ("$now", now.ToUnixTimeMilliseconds())) == 0) throw new ChatException("invite_active");
        db.Exec("""
            INSERT INTO invite_generation VALUES($id,1)
            ON CONFLICT(participant_id) DO UPDATE SET generation=generation+1
            """, ("$id", id));
        transaction.Commit();
        signal.Notify(chat);
        return (secret, expires);
    }

    public void Revoke(long participantId)
    {
        using var db = database.Open();
        var chatId = db.Scalar("SELECT chat_id FROM participant WHERE id = $id", ("$id", participantId));
        if (chatId == 0) throw new ChatException("not_found");
        db.Exec("UPDATE participant SET revoked_at = ifnull(revoked_at, $now) WHERE id = $id",
            ("$id", participantId), ("$now", clock.GetUtcNow().ToUnixTimeMilliseconds()));
        signal.Notify(chatId);
    }

    internal static Caller ReadCaller(SqliteDataReader r) =>
        new(r.GetInt64(0), r.GetInt64(1), r.GetString(2), (ChatMode)r.GetInt32(3), (Product)r.GetInt32(4), r.GetInt64(5));

    internal static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static byte[] Hash(string secret) => SHA256.HashData(Encoding.UTF8.GetBytes(secret));
}
