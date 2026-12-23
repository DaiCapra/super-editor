namespace SuperEditor.Tests;

/// <summary>
/// A folder of a test's own in the system's temp folder. It isn't there until something is written to it, and it's
/// deleted when the test is done.
/// </summary>
internal sealed class TempFolder : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "super-editor-tests", Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Writes a file and gives its path back, making the folder it goes in. A file written twice in a row can get the
    /// same time, so each write is stamped later than the one before, as an edit by hand would be.
    /// </summary>
    public static string Write(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var before = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : (DateTime?)null;
        File.WriteAllText(file, text);
        if (before is { } last && File.GetLastWriteTimeUtc(file) <= last)
        {
            File.SetLastWriteTimeUtc(file, last.AddSeconds(1));
        }

        return file;
    }

    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
        else if (File.Exists(Root))
        {
            // A test that wants nowhere to save to puts a file in the folder's place, which is still there when it fails.
            File.Delete(Root);
        }
    }
}
