using AIChatko.Chat;
using AIChatko.Data;
using AIChatko.Owner;

namespace AIChatko;

/// <summary>Server commands that run instead of the web app.</summary>
public static class Commands
{
    public const string Version = "1";

    /// <summary>Returns an exit code, or null when the arguments contain no command.</summary>
    public static int? TryRun(string[] args, TextReader input, TextWriter output, Func<Database> database)
    {
        try
        {
            switch (args)
            {
                case ["--version", ..]:
                    output.WriteLine(Version);
                    return 0;
                case ["create-owner", var name]:
                    new OwnerAccount(database(), TimeProvider.System).Create(name, ReadPassword(input, output));
                    output.WriteLine("Owner created.");
                    return 0;
                case ["reset-password"]:
                    new OwnerAccount(database(), TimeProvider.System).ResetPassword(ReadPassword(input, output));
                    output.WriteLine("Password changed. All logins have ended.");
                    return 0;
                case ["create-owner" or "reset-password", ..]:
                    output.WriteLine("Usage: create-owner <name> | reset-password. The password is read from standard input.");
                    return 1;
                default:
                    return null;
            }
        }
        catch (ChatException e)
        {
            output.WriteLine(e.Code switch
            {
                "password_invalid" => $"The password must have {OwnerAccount.MinPasswordLength} to 256 characters.",
                "owner_exists" => "An owner already exists. Use reset-password to change the password.",
                "owner_missing" => "There is no owner yet. Use create-owner <name>.",
                _ => "The name must have 1 to 40 characters.",
            });
            return 1;
        }
    }

    private static string ReadPassword(TextReader input, TextWriter output)
    {
        if (input != Console.In || Console.IsInputRedirected) return input.ReadLine() ?? "";
        output.Write("Password (not shown): ");
        var password = new System.Text.StringBuilder();
        while (Console.ReadKey(intercept: true) is { Key: not ConsoleKey.Enter } key)
        {
            if (key.Key == ConsoleKey.Backspace) password.Length = Math.Max(0, password.Length - 1);
            else if (!char.IsControl(key.KeyChar)) password.Append(key.KeyChar);
        }
        output.WriteLine();
        return password.ToString();
    }
}
