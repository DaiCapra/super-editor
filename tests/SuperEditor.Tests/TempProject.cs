namespace SuperEditor.Tests;

/// <summary>A project folder of a test's own, with real scene files in it, deleted when the test is done.</summary>
internal sealed class TempProject : IDisposable
{
    public TempProject()
    {
        Root = Path.Combine(Path.GetTempPath(), "super-editor-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Scenes);
    }

    public string Root { get; }

    public string Scenes => Path.Combine(Root, "content", "scenes");

    /// <summary>The file a scene of this name is kept in.</summary>
    public string FileOf(string scene) => Path.Combine(Scenes, scene.Replace('/', Path.DirectorySeparatorChar) + ".json");

    /// <summary>
    /// Writes a scene's file. A file written twice in a row can get the same time, so each write is stamped later than
    /// the one before, as an edit by hand would be.
    /// </summary>
    public string Write(string scene, string json)
    {
        string file = FileOf(scene);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var before = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : (DateTime?)null;
        File.WriteAllText(file, json);
        if (before is { } last && File.GetLastWriteTimeUtc(file) <= last)
        {
            File.SetLastWriteTimeUtc(file, last.AddSeconds(1));
        }

        return file;
    }

    /// <summary>Opens the project as the editor does when it's started with its folder.</summary>
    public SceneSession Open() => SceneSession.Start(Root);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
            // Something still has a file open. The folder is in the system's temp folder, which is cleared anyway.
        }
    }
}
