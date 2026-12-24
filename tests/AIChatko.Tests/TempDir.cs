namespace AIChatko.Tests;

public sealed class TempDir : IDisposable
{
    public string Path { get; } = Directory.CreateTempSubdirectory("aichatko-test-").FullName;
    public string File(string name) => System.IO.Path.Combine(Path, name);
    public void Dispose()
    {
        // Do not clear the SQLite connection pools here: that would close the databases of tests that are still running.
        // On Windows the folder then stays until the system cleans its temporary files.
        try { Directory.Delete(Path, true); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
