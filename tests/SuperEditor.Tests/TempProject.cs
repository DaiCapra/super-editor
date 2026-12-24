namespace SuperEditor.Tests;

/// <summary>A project folder of a test's own, with real scene files in it, deleted when the test is done.</summary>
internal sealed class TempProject : TempFolder
{
    public TempProject() => Directory.CreateDirectory(Scenes);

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

    /// <summary>A project that opens on this scene, called yard, and has a torch that can be placed in it.</summary>
    public static TempProject Yard(string json) => With(
        ("yard", json),
        ("props/torch", """{ "entities": { "flame": { "transform": { "position": [1, 0, 0] }, "model": "models/flame.glb" } } }"""));

    /// <summary>The file a scene of this name is kept in.</summary>
    public string FileOf(string scene) => Path.Combine(Scenes, scene.Replace('/', Path.DirectorySeparatorChar) + ".json");

    /// <summary>Writes a scene's file and gives its path back.</summary>
    public string Write(string scene, string json) => WriteFile(FileOf(scene), json);

    public string Read(string scene) => File.ReadAllText(FileOf(scene));

    /// <summary>Opens the project as the editor does when it's started with its folder, with an entity selected.</summary>
    public SceneSession Open(string? selected = null)
    {
        var session = SceneSession.Start(Root);
        session.Select(selected);
        return session;
    }
}
