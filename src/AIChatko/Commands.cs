using AIChatko.Data;

namespace AIChatko;

/// <summary>Server commands that run instead of the web app.</summary>
public static class Commands
{
    public const string Version = "1";

    /// <summary>Returns an exit code, or null when the arguments contain no command.</summary>
    public static int? TryRun(string[] args, TextReader input, TextWriter output, Func<Database> database)
    {
        switch (args.FirstOrDefault())
        {
            case "--version":
                output.WriteLine(Version);
                return 0;
            default:
                return null;
        }
    }
}
