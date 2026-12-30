using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Rendition;
using Super;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Browser;

/// <summary>What came of making a file's picture.</summary>
/// <param name="Key">What the picture is called in the cache, or null when the file has none.</param>
/// <param name="TryAgain">Whether the system couldn't read a file now, which another program may only have open for a moment.</param>
public sealed record MadeThumbnail(string? Key, ThumbnailPixels? Picture, bool TryAgain = false)
{
    public static MadeThumbnail None { get; } = new(null, null);
}

/// <summary>
/// Makes the small pictures of files, or takes them from the cache. It's slow, so it's used beside the interface, by one
/// thread at a time: it has readers of its own that keep what they read.
/// </summary>
/// <param name="content">The folder with the content the project's game was last built with, or null when it has no game.</param>
/// <param name="scenes">The project's scenes and prefabs, or null when it has none.</param>
public sealed class ThumbnailMaker(ProjectFolder project, string? content, SceneFolder? scenes = null)
{
    /// <summary>How wide or tall a picture is at most, which is enough for the biggest tile on a display with two pixels a unit.</summary>
    public const int Side = 256;

    private readonly RecordFolder _records = new(project);
    private readonly ThumbnailCache _cache = new(project);

    /// <summary>What the game was built with, and the list of it that this was read from.</summary>
    private (FileStamp Stamp, CookedFolder Files)? _built;

    /// <summary>The file that lists what a build cooked. It's another one after a build that changed anything.</summary>
    public static string ManifestIn(string content) => Path.Combine(content, ContentManifest.FileName);

    /// <summary>The picture of a texture, of a model, of the model that a record names, or of all the models in a prefab.</summary>
    public MadeThumbnail Make(ContentItem item)
    {
        try
        {
            string file = project.FileOf(ContentFolder.InProject(item.Path));
            return item.Kind switch
            {
                FileKind.Texture => OfTexture(file),
                FileKind.Model => OfModel(item.Path),
                FileKind.Prefab => OfPrefab(item.Path),
                FileKind.Record => ModelOf(item.Path, file) is { } model ? OfModel(model) : MadeThumbnail.None,
                _ => MadeThumbnail.None,
            };
        }
        catch (Exception e)
        {
            // What reads pictures and models can fail in any way on a broken file, and that file then has no picture. One
            // that ends too soon is broken as well, though the system calls it a failure to read.
            return MadeThumbnail.None with { TryAgain = TextFiles.IsFailure(e) && e is not EndOfStreamException };
        }
    }

    private MadeThumbnail OfTexture(string file)
    {
        byte[] bytes = Read(file);
        return Kept("texture", Convert.ToHexStringLower(SHA256.HashData(bytes)), () =>
        {
            var picture = GeneratedTexture.Decode(bytes, file);
            return new ThumbnailPixels(picture.Width, picture.Height, picture.Pixels).Fit(Side);
        });
    }

    private MadeThumbnail OfModel(string name)
    {
        if (Built() is not { } files)
        {
            return MadeThumbnail.None;
        }

        // A file that was cooked into several models is in there only as those, and the first stands for it.
        string? known = files.Parts(name).Select(part => $"{name}#{part}").Prepend(name).FirstOrDefault(each => files.KindOf(each) == ContentKind.Model);
        return known is null ? MadeThumbnail.None : Kept("model", files.HashOf(known), () => ThumbnailModel.Draw(ReadModel(files, known), Side));
    }

    /// <summary>The picture of everything in a prefab that has a model, where the prefab has it.</summary>
    private MadeThumbnail OfPrefab(string path)
    {
        if (scenes is null || Built() is not { } files || ContentFiles.SceneIn(path) is not { } name)
        {
            return MadeThumbnail.None;
        }

        (string Model, Matrix4x4 World)[] placed =
        [
            .. new SceneFiles(scenes, name, null).Placed
                .Where(one => one is { Look: PlacedLook.Model, Model: not null } && files.KindOf(one.Model) == ContentKind.Model)
                .Select(one => (one.Model!, one.World)),
        ];
        return placed.Length == 0
            ? MadeThumbnail.None
            : Kept("prefab", string.Join(' ', placed.Select(one => $"{files.HashOf(one.Model)} {one.World}")), () => ThumbnailModel.Draw(Together(files, placed), Side));
    }

    /// <summary>Several models as one, each moved to where it's placed.</summary>
    private static ModelData Together(CookedFolder files, IReadOnlyList<(string Model, Matrix4x4 World)> placed)
    {
        var vertices = new List<Vertex>();
        var indices = new List<uint>();
        var parts = new List<ModelPart>();
        var materials = new List<ModelMaterial>();
        var textures = new List<TextureData>();
        foreach (var (name, world) in placed)
        {
            var model = ReadModel(files, name);
            uint firstVertex = (uint)vertices.Count;
            uint firstIndex = (uint)indices.Count;
            int firstMaterial = materials.Count;
            int firstTexture = textures.Count;
            var turn = Matrix4x4.Invert(world, out var back) ? Matrix4x4.Transpose(back) : Matrix4x4.Identity;
            vertices.AddRange(model.Vertices.Select(vertex => vertex with
            {
                Position = Vector3.Transform(vertex.Position, world),
                Normal = Vector3.TransformNormal(vertex.Normal, turn),
            }));
            indices.AddRange(model.Indices.Select(index => index + firstVertex));
            parts.AddRange(model.Parts.Select(part => part with { FirstIndex = part.FirstIndex + firstIndex, Material = part.Material + firstMaterial }));
            materials.AddRange(model.Materials.Select(material => material with
            {
                BaseColorTexture = material.BaseColorTexture < 0 ? material.BaseColorTexture : material.BaseColorTexture + firstTexture,
            }));
            textures.AddRange(model.Textures);
        }

        return new ModelData { Vertices = [.. vertices], Indices = [.. indices], Parts = [.. parts], Materials = [.. materials], Textures = [.. textures] };
    }

    /// <summary>
    /// Reads a cooked model. Of the textures that it shares with others only those with its colours are read, as the rest
    /// can be many times bigger than everything that shows in a small picture.
    /// </summary>
    private static ModelData ReadModel(CookedFolder files, string name)
    {
        var left = new Dictionary<TextureData, string>();
        using var stream = files.Open(name);
        var model = ModelFile.Read(stream, name, Leave, files.OpenObject);
        foreach (int texture in model.Materials.Select(material => material.BaseColorTexture).Where(texture => texture >= 0).Distinct())
        {
            if (left.TryGetValue(model.Textures[texture], out string? hash))
            {
                using var shared = files.OpenObject(hash);
                model.Textures[texture] = TextureData.Read(shared, name);
            }
        }

        return model;

        TextureData Leave(string hash)
        {
            var texture = new TextureData { Width = 1, Height = 1, Kind = TextureKind.Color, Mips = [] };
            left.Add(texture, hash);
            return texture;
        }
    }

    /// <summary>The picture that was made of the same bytes before, or a new one, which is kept.</summary>
    private MadeThumbnail Kept(string what, string hash, Func<ThumbnailPixels?> make)
    {
        string key = ThumbnailCache.KeyOf(what, hash);
        if (_cache.Read(key) is { } kept)
        {
            return new MadeThumbnail(key, kept);
        }

        if (make() is not { } made)
        {
            return MadeThumbnail.None;
        }

        _cache.Write(key, made);
        return new MadeThumbnail(key, made);
    }

    /// <summary>What the game was last built with, or null when it never was.</summary>
    private CookedFolder? Built()
    {
        if (content is null || FileStamp.Of(ManifestIn(content)) is var stamp && stamp == FileStamp.Missing)
        {
            return null;
        }

        if (_built is not { } built || built.Stamp != stamp)
        {
            _built = built = (stamp, new CookedFolder(content));
        }

        return built.Files;
    }

    /// <summary>The model a record names, or null when it names none.</summary>
    private string? ModelOf(string path, string file)
    {
        string? catalog = _records.Catalogs().Where(folder => ContentFolder.IsIn(path, folder)).MaxBy(folder => folder.Length);
        return catalog is not null && _records.Schema(catalog, retry: true).Schema is { } schema
            ? ModelIn(JsonFiles.Parse(Encoding.UTF8.GetString(TextFiles.WithoutByteOrderMark(Read(file)))), schema)
            : null;
    }

    /// <summary>The first model that a value names. A record's own fields go before what's inside others.</summary>
    private static string? ModelIn(JsonElement? value, FieldSchema schema)
    {
        if (schema.IsModel)
        {
            return JsonValues.TextOf(value ?? schema.Default) is { Length: > 0 } name ? name : null;
        }

        IEnumerable<(JsonElement? Value, FieldSchema? Schema)> inside = value switch
        {
            { ValueKind: JsonValueKind.Object } fields when schema.Names.Count > 0 => schema.Names.Select(name => (fields.TryGetProperty(name, out var found) ? found : (JsonElement?)null, schema.Field(name))),
            { ValueKind: JsonValueKind.Object } entries => entries.EnumerateObject().Select(entry => ((JsonElement?)entry.Value, schema.Entries)),
            { ValueKind: JsonValueKind.Array } items => items.EnumerateArray().Select(item => ((JsonElement?)item, schema.Items)),
            _ => [],
        };
        return inside
            .OrderByDescending(field => field.Schema?.IsModel)
            .Select(field => field.Schema is { } known ? ModelIn(field.Value, known) : null)
            .FirstOrDefault(name => name is not null);
    }

    /// <summary>Reads a file and lets every other program change, move or delete it meanwhile, as nobody asked for this.</summary>
    private static byte[] Read(string file)
    {
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        byte[] bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }
}
