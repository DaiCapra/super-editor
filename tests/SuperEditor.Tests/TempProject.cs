namespace SuperEditor.Tests;

/// <summary>A project folder of a test's own, with real scene files in it, deleted when the test is done.</summary>
internal sealed class TempProject : TempFolder
{
    /// <summary>A scene with one entity at its top, whose place is taken by the entity that places it.</summary>
    public const string Lamp = """
        {
          "entities": {
            "post": {
              "transform": { "position": [0, 2, 0], "rotation": [0, 90, 0] },
              "model": "models/lamp.glb",
              "children": {
                "flame": { "transform": { "position": [0, 1, 0] }, "pointLight": { "range": 6, "color": [1, 0.6, 0.2] } },
              },
            },
          },
        }
        """;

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
        ("props/torch", """{ "entities": { "bracket": {}, "flame": { "transform": { "position": [1, 0, 0] }, "model": "models/flame.glb" } } }"""));

    /// <summary>The same, with <see cref="Lamp"/> as props/lamp.</summary>
    public static TempProject YardWithLamp(string json)
    {
        var project = Yard(json);
        project.Write("props/lamp", Lamp);
        return project;
    }

    public string Prefabs => Path.Combine(Root, "content", "prefabs");

    /// <summary>The file a scene of this name is kept in, or a prefab's for a name that ends in <c>.prefab</c>.</summary>
    public string FileOf(string scene) => scene.EndsWith(".prefab", StringComparison.Ordinal)
        ? Path.Combine(Prefabs, scene.Replace('/', Path.DirectorySeparatorChar))
        : Path.Combine(Scenes, scene.Replace('/', Path.DirectorySeparatorChar) + ".scene");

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
