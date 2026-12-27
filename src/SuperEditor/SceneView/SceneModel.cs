using System.Numerics;
using Rendition;
using Super;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>What a cooked model leaves out of its own bytes, as other models have the same.</summary>
/// <param name="Files">The build it's all in.</param>
/// <param name="Pictures">The hash of each of its pictures. They stay in the build until they're needed, as those of a big scene are too much to keep.</param>
/// <param name="Triangles">Its triangles by their hash, which are small and it can't be shown without.</param>
public sealed record SharedParts(CookedFolder Files, IReadOnlySet<string> Pictures, IReadOnlyDictionary<string, byte[]> Triangles)
{
    /// <summary>One of the things a build keeps for its models to share, read whole, as it could still fail half way.</summary>
    internal static byte[] Read(CookedFolder files, string hash)
    {
        using var stored = files.OpenObject(hash);
        byte[] read = new byte[stored.Length];
        stored.ReadExactly(read);
        return read;
    }
}

/// <summary>A model of the game's last build that was read whole, so that nothing about it can fail any more once it's shown.</summary>
/// <param name="Name">Its name in the game's content, such as <c>props/log.glb</c>.</param>
/// <param name="Hash">What the build calls its bytes, which another build does too when they're the same.</param>
/// <param name="Bytes">The cooked model.</param>
/// <param name="Shared">What the build keeps beside it for other models to share.</param>
/// <param name="Box">The box round it.</param>
/// <param name="Weight">How many bytes go to the GPU with it, its pictures among them.</param>
public sealed record SceneModel(string Name, string Hash, byte[] Bytes, SharedParts Shared, ModelBox Box, long Weight)
{
    /// <summary>
    /// Reads a model from cooked content, which takes a moment for a big one, or gives null when there's none by that
    /// name. What it throws for one that can't be read is only for telling a file that's busy from a broken one.
    /// </summary>
    public static SceneModel? Read(CookedFolder files, string name)
    {
        if (files.KindOf(name) != ContentKind.Model)
        {
            return null;
        }

        byte[] bytes = files.Read(name);
        long weight = bytes.Length;
        var triangles = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var pictures = new HashSet<string>(StringComparer.Ordinal);
        using var stream = new MemoryStream(bytes, writable: false);
        var model = ModelFile.Read(stream, name, Picture, Triangles);

        // The game's own surface shaders aren't among the editor's. Without them the model is drawn as any other is, and
        // it has to be written again without them, with everything it shares inside it.
        if (model.MaterialShaders.Any(shader => shader is not null))
        {
            Array.Clear(model.MaterialShaders);
            bytes = model.ToBytes();
            weight = bytes.Length;
            triangles.Clear();
            pictures.Clear();
        }

        return new SceneModel(name, files.HashOf(name), bytes, new SharedParts(files, pictures, triangles), BoxOf(model), weight);

        TextureData Picture(string hash)
        {
            using var picture = files.OpenObject(hash);
            weight += picture.Length;
            pictures.Add(hash);
            return TextureData.Read(picture, name);
        }

        Stream Triangles(string hash)
        {
            byte[] read = SharedParts.Read(files, hash);
            weight += read.Length;
            triangles[hash] = read;
            return new MemoryStream(read, writable: false);
        }
    }

    /// <summary>The box round a model as it's drawn standing still. One that has no size can't be shown.</summary>
    private static ModelBox BoxOf(ModelData model)
    {
        var (min, max) = (new Vector3(float.PositiveInfinity), new Vector3(float.NegativeInfinity));
        foreach (var vertex in model.Vertices)
        {
            (min, max) = (Vector3.Min(min, vertex.Position), Vector3.Max(max, vertex.Position));
        }

        float across = Vector3.Distance(min, max);
        return float.IsFinite(across) && across > 0f ? new ModelBox(min, max) : throw new InvalidDataException("There's nothing to see in this model.");
    }
}
