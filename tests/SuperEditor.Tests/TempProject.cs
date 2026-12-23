namespace SuperEditor.Tests;

/// <summary>A project folder of a test's own, with real scene files in it, deleted when the test is done.</summary>
internal sealed class TempProject : IDisposable
{
    private readonly TempFolder _folder = new();

    public TempProject() => Directory.CreateDirectory(Scenes);

    public string Root => _folder.Root;

    public string Scenes => Path.Combine(Root, "content", "scenes");

    /// <summary>A project with these scenes in it.</summary>
    public static TempProject With(params (string Scene, string Json)[] scenes)
    {
        var project = new TempProject();
        foreach (var (scene, json) in scenes)
        {
            project.Write(scene, json);
        }

        return project;
    }

    /// <summary>The file a scene of this name is kept in.</summary>
    public string FileOf(string scene) => Path.Combine(Scenes, scene.Replace('/', Path.DirectorySeparatorChar) + ".json");

    /// <summary>Writes a scene's file, stamped later than it was, and gives its path back.</summary>
    public string Write(string scene, string json) => TempFolder.Write(FileOf(scene), json);

    /// <summary>Opens the project as the editor does when it's started with its folder.</summary>
    public SceneSession Open() => SceneSession.Start(Root);

    public void Dispose()
    {
        try
        {
            _folder.Dispose();
        }
        catch (IOException)
        {
            // Something still has a file open. The folder is in the system's temp folder, which is cleared anyway.
        }
    }
}
