using System.Security.Cryptography;
using AIChatko.Chat;
using AIChatko.Data;
using Microsoft.AspNetCore.Identity;

namespace AIChatko.Owner;

/// <summary>The single owner. The security stamp changes with the password and ends older logins.</summary>
public sealed class OwnerAccount(Database database)
{
    public const int MinPasswordLength = 12;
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

    public bool IsCurrent(string stamp)
    {
        using var db = database.Open();
        return db.Scalar("SELECT count(*) FROM owner WHERE security_stamp = $stamp", ("$stamp", stamp)) == 1;
    }

    /// <summary>Sets a new password, ends all logins and returns the new stamp.</summary>
    public string SetPassword(string password)
    {
        RequireStrong(password);
        var stamp = NewStamp();
        using var db = database.Open();
        if (db.Exec("UPDATE owner SET password_hash = $hash, security_stamp = $stamp",
                ("$hash", Hasher.HashPassword(this, password)), ("$stamp", stamp)) == 0)
            throw new ChatException("owner_missing");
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

    private static string NewStamp() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
}
