using System.Numerics;
using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Rendition;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Checking;
using SuperEditor.Forms;
using SuperEditor.Play;
using SuperEditor.Records;
using SuperEditor.SceneView;
using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.SceneView;

/// <summary>A game that is only the form of a record, whose list of models has a preview.</summary>
internal sealed class RecordForm : IGame
{
    private readonly UiView _form;

    public RecordForm(InnerGames inner, GamePlay play, SceneSession session, RecordSession records)
    {
        var edits = new FieldEdits(records, new NotingRunner()) { Preview = new ModelPreview(inner, play) };
        _form = new RecordPanel(records, edits, new RecordNames(records, new NotingRunner()), new ContentCheck(play, session));
    }

    /// <summary>Whether the form shows. It can go away while the list is open.</summary>
    public bool Shows { get; set; } = true;

    public UiView? Ui => Shows ? _form : null;

    public void Update(GameTime time)
    {
    }
}

/// <summary>The form of the sample's axe, which has a model, on a copy of the project whose game was built with models of a test's own.</summary>
internal sealed class ModelPreviewHost(TempProject project, HeadlessRun<RecordForm> run) : EditorHost<RecordForm>(project, run)
{
    /// <summary>The game inside the preview, or null while there's none.</summary>
    public InnerGame<ModelPreviewGame>? Picture => (InnerGame<ModelPreviewGame>?)Run.Service<InnerGames>().Running.SingleOrDefault();

    /// <param name="built">The models the project's game was built with.</param>
    /// <param name="hasGame">Whether the project says how its game is built.</param>
    public static ModelPreviewHost Start(string[] built, bool hasGame = true)
    {
        var project = CommandProject.Sample();
        if (!hasGame)
        {
            File.Delete(Path.Combine(project.Root, GameProfile.FileName));
        }

        Build(project, built);
        var session = project.Open();
        var records = new RecordSession(session);
        records.Reveal("items/axe");
        var run = HeadlessGame.Create<RecordForm>(1, services => services.AddSingleton(GamePlay.For(project.Root)).AddSingleton(session).AddSingleton(records));
        run.Ticks(2);
        return new ModelPreviewHost(project, run);
    }

    /// <summary>Builds the project's game with these models, each a triangle, but for one that's called broken.</summary>
    public static void Build(TempProject project, params string[] models)
    {
        string content = Path.Combine(project.Root, "src", "Crypt", "bin", "Debug", "net10.0", "content");
        var assets = new Dictionary<string, ManifestEntry>();
        foreach (string model in models)
        {
            byte[] cooked = model.Contains("broken") ? [1, 2, 3, 4, 5, 6, 7, 8] : Triangle.ToBytes();
            string hash = Convert.ToHexStringLower(SHA256.HashData(cooked));
            string file = Path.Combine(content, ContentManifest.ObjectPath(hash));
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, cooked);
            assets.Add(model, new ManifestEntry(ContentKind.Model, hash, cooked.Length));
        }

        Directory.CreateDirectory(content);
        File.WriteAllBytes(Path.Combine(content, ContentManifest.FileName), new ContentManifest("desktop", assets).Serialize());
    }

    /// <summary>Plays until something is so, as a model is read beside the game.</summary>
    public void Until(Func<bool> so)
    {
        for (int i = 0; i < 2000 && !so(); i++)
        {
            Run.Ticks(1);
            Thread.Sleep(1);
        }

        Assert.True(so());
    }

    /// <summary>Closes the list with the keyboard, which leaves the box to search in first.</summary>
    public void Close()
    {
        Press(Key.Escape);
        Press(Key.Escape);
        Assert.False(Has("model-preview"));
    }

    /// <summary>Checks that nothing keeps the picture, or the window with it, being drawn.</summary>
    public void AssertRests()
    {
        Run.Ticks(ModelPreview.RestAfter + 2);
        Assert.True(Picture is null or { Hidden: true, Paused: true });
    }

    /// <summary>Ten units wide and far from the origin.</summary>
    private static ModelData Triangle { get; } = new()
    {
        Vertices = [.. new Vector3[] { new(100f, 0f, 0f), new(110f, 0f, 0f), new(105f, 4f, 3f) }
            .Select(point => new Vertex(point, Vector3.UnitY, new Vector4(1f, 0f, 0f, 1f), Vector2.Zero))],
        Indices = [0, 1, 2],
        Parts = [new ModelPart { IndexCount = 3 }],
        Materials = [new ModelMaterial { BaseColor = Vector4.One, BaseColorTexture = -1, NormalTexture = -1, SurfaceTexture = -1, EmissiveTexture = -1 }],
        Textures = [],
    };
}
