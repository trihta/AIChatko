using AIChatko;
using AIChatko.Data;

if (Commands.TryRun(args, Console.In, Console.Out, () => new Database("aichatko.db")) is { } exitCode) return exitCode;
return 0;
