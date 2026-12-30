using System.Numerics;
using System.Security.Cryptography;
using Rendition;
using Super;
using SuperEditor.Play;

namespace SuperEditor.Tests.SceneView;

/// <summary>What a build of a project's game leaves of its content, with models of a test's own in it.</summary>
internal static class CookedBuild
{
    /// <summary>Says that a project is of a game, so that a build of it is looked for.</summary>
    public static void AddGame(TempProject project)
    {
        File.WriteAllText(Path.Combine(project.Root, GameProfile.FileName), """{ "name": "Crypt", "gameProject": "src/Crypt/Crypt.csproj" }""");
        string code = Path.Combine(project.Root, "src", "Crypt");
        Directory.CreateDirectory(code);
        File.WriteAllText(Path.Combine(code, "Crypt.csproj"), "<Project />");
    }

    /// <summary>The folder the build's content is in.</summary>
    public static string Content(TempProject project) => Path.Combine(project.Root, "src", "Crypt", "bin", "editor", "bin", "Crypt", "debug", "content");

    /// <summary>
    /// Builds the project's game with these models, and no others. One that's null is broken. With
    /// <paramref name="shares"/>, their pictures and triangles are kept beside them, as Super does for models that share them.
    /// </summary>
    public static void Write(TempProject project, bool shares, params (string Name, ModelData? Model)[] models)
    {
        string content = Content(project);
        var assets = new Dictionary<string, ManifestEntry>();
        var objects = new List<string>();
        foreach (var (name, model) in models)
        {
            byte[] cooked = model is null ? [1, 2, 3, 4, 5, 6, 7, 8] : shares ? model.ToBytes(picture => Shared(picture.ToBytes()), Shared) : model.ToBytes();
            assets.Add(name, new ManifestEntry(ContentKind.Model, Store(cooked), cooked.Length));
        }

        Directory.CreateDirectory(content);
        string manifest = Path.Combine(content, ContentManifest.FileName);
        var last = File.Exists(manifest) ? File.GetLastWriteTimeUtc(manifest) : DateTime.MinValue;
        File.WriteAllBytes(manifest, new ContentManifest("desktop", assets, objects).Serialize());

        // Two builds in a test can come within one tick of the system's clock, and would look like the same one.
        if (File.GetLastWriteTimeUtc(manifest) <= last)
        {
            File.SetLastWriteTimeUtc(manifest, last.AddSeconds(1));
        }

        string Shared(byte[] bytes)
        {
            string hash = Store(bytes);
            objects.Add(hash);
            return hash;
        }

        string Store(byte[] bytes)
        {
            string hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            string file = Path.Combine(content, ContentManifest.ObjectPath(hash));
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, bytes);
            return hash;
        }
    }

    public static void Write(TempProject project, params (string Name, ModelData? Model)[] models) => Write(project, shares: false, models);

    /// <summary>A model that is one triangle.</summary>
    /// <param name="picture">What it's painted with, or null for nothing.</param>
    /// <param name="shader">The game's own shader it's drawn with, or null for Super's.</param>
    /// <param name="mesh">What its one mesh is called, or null for a model that names none.</param>
    public static ModelData Triangle(Vector3 a, Vector3 b, Vector3 c, TextureData? picture = null, string? shader = null, string? mesh = null) => new()
    {
        Vertices = [.. new[] { a, b, c }.Select(point => new Vertex(point, Vector3.UnitY, new Vector4(1f, 0f, 0f, 1f), Vector2.Zero))],
        Indices = [0, 1, 2],
        Parts = [new ModelPart { IndexCount = 3 }],
        Materials = [new ModelMaterial { BaseColor = Vector4.One, BaseColorTexture = picture is null ? -1 : 0, NormalTexture = -1, SurfaceTexture = -1, EmissiveTexture = -1 }],
        MaterialShaders = shader is null ? [] : [new ModelMaterialShader(shader, [], [])],
        MeshNames = mesh is null ? [] : [mesh],
        Textures = picture is null ? [] : [picture],
    };

    /// <summary>A model that reaches from one corner of a box to the other.</summary>
    public static ModelData Block(Vector3 min, Vector3 max, TextureData? picture = null, string? shader = null, string? mesh = null) =>
        Triangle(min, max, max with { X = min.X }, picture, shader, mesh);

    /// <summary>A picture of one colour.</summary>
    public static TextureData Picture(int side, byte shade)
    {
        byte[] pixels = new byte[side * side * 4];
        Array.Fill(pixels, shade);
        return new TextureData { Width = side, Height = side, Kind = TextureKind.Color, Mips = [pixels] };
    }
}
