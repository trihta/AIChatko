using System.Security.Cryptography;
using System.Text;
using AIChatko.Chat;
using AIChatko.Data;
using Microsoft.AspNetCore.Identity;

namespace AIChatko.Owner;

/// <summary>The single owner. The security stamp changes with the password.</summary>
public sealed class OwnerAccount(Database database, TimeProvider clock)
{
    public const int MinPasswordLength = 12;
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromDays(7);
    private const int MaxPasswordLength = 256;
    private const int MaxNameLength = 40;

    /// <summary>False for input that can never be right, so it needs no password check.</summary>
    public static bool Plausible(string name, string password) => name.Length <= MaxNameLength && password.Length <= MaxPasswordLength;

    private static readonly PasswordHasher<OwnerAccount> Hasher = new();
    private static readonly string UnusedHash = Hasher.HashPassword(null!, NewStamp());

    public void Create(string name, string password)
    {
        name = name.Trim();
        if (name.Length is 0 or > MaxNameLength) throw new ChatException("name_invalid");
        RequireStrong(password);
        using var db = database.Open();
        if (db.Exec("INSERT OR IGNORE INTO owner(id, name, password_hash, security_stamp) VALUES(1, $name, $hash, $stamp)",
                ("$name", name), ("$hash", Hasher.HashPassword(this, password)), ("$stamp", NewStamp())) == 0)
            throw new ChatException("owner_exists");
    }

    /// <summary>Returns the security stamp for the login, or null when name or password is wrong.</summary>
    public string? Verify(string name, string password)
    {
        using var db = database.Open();
        var owner = db.Query("SELECT name, password_hash, security_stamp FROM owner",
            r => new { Name = r.GetString(0), Hash = r.GetString(1), Stamp = r.GetString(2) }).SingleOrDefault();
        // Always hash, so the response time does not show whether the name was right.
        var passwordOk = password.Length <= MaxPasswordLength
            && Hasher.VerifyHashedPassword(this, owner?.Hash ?? UnusedHash, password) != PasswordVerificationResult.Failed;
        return owner is not null && passwordOk && InviteService.Same(owner.Name, name.Trim()) ? owner.Stamp : null;
    }

    /// <summary>Starts a login after Verify and returns its secret token.</summary>
    public string StartSession(string stamp)
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var now = clock.GetUtcNow();
        using var db = database.Open();
        db.Exec("DELETE FROM owner_session WHERE expires_at <= $now", ("$now", now.ToUnixTimeMilliseconds()));
        // The password may have changed since it was checked.
        if (db.Exec("""
            INSERT INTO owner_session(token_hash, expires_at)
            SELECT $token, $expires FROM owner WHERE security_stamp = $stamp
            """, ("$token", Hash(token)), ("$expires", (now + SessionLifetime).ToUnixTimeMilliseconds()), ("$stamp", stamp)) == 0)
            throw new ChatException("password_changed");
        return token;
    }

    /// <summary>Returns whether the login is still valid, and extends it while it is used.</summary>
    public bool TouchSession(string token)
    {
        var now = clock.GetUtcNow();
        using var db = database.Open();
        var expires = db.Scalar("SELECT expires_at FROM owner_session WHERE token_hash = $token", ("$token", Hash(token)));
        if (expires <= now.ToUnixTimeMilliseconds()) return false;
        var extended = now + SessionLifetime;
        // Writing once an hour is enough.
        if (expires < (extended - TimeSpan.FromHours(1)).ToUnixTimeMilliseconds())
            db.Exec("UPDATE owner_session SET expires_at = $expires WHERE token_hash = $token",
                ("$expires", extended.ToUnixTimeMilliseconds()), ("$token", Hash(token)));
        return true;
    }

    // This check only reads expiry. Reconnects and automatic page reads can extend the sliding login even on an unattended tab.
    public bool SessionValid(string token)
    {
        using var db = database.Open();
        return db.Scalar("SELECT expires_at FROM owner_session WHERE token_hash=$token",
            ("$token", Hash(token))) > clock.GetUtcNow().ToUnixTimeMilliseconds();
    }

    public void EndSession(string token)
    {
        using var db = database.Open();
        db.Exec("DELETE FROM owner_session WHERE token_hash = $token", ("$token", Hash(token)));
    }

    /// <summary>Sets a new password if it has not changed since Verify returned this stamp. Ends all logins and returns the new stamp.</summary>
    public string ChangePassword(string verifiedStamp, string password) =>
        SetPassword(password, verifiedStamp) ?? throw new ChatException("password_changed");

    /// <summary>Sets a new password without knowing the old one, and ends all logins. Only for the server command.</summary>
    public void ResetPassword(string password)
    {
        if (SetPassword(password, null) is null) throw new ChatException("owner_missing");
    }

    private string? SetPassword(string password, string? onlyIfStamp)
    {
        RequireStrong(password);
        var stamp = NewStamp();
        var hash = Hasher.HashPassword(this, password);
        using var db = database.Open();
        using var transaction = db.BeginTransaction();
        if (db.Exec("UPDATE owner SET password_hash = $hash, security_stamp = $new WHERE $old IS NULL OR security_stamp = $old",
                ("$hash", hash), ("$new", stamp), ("$old", onlyIfStamp)) == 0) return null;
        db.Exec("DELETE FROM owner_session");
        transaction.Commit();
        return stamp;
    }

    public string Name
    {
        get
        {
            using var db = database.Open();
            return db.Query("SELECT name FROM owner", r => r.GetString(0)).Single();
        }
    }

    private static void RequireStrong(string password)
    {
        if (password.Length is < MinPasswordLength or > MaxPasswordLength) throw new ChatException("password_invalid");
    }

    private static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    private static string NewStamp() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
}
