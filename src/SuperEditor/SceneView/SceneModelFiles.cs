using System.Collections.Concurrent;
using Rendition;
using Super;
using SuperEditor.Files;

namespace SuperEditor.SceneView;

/// <summary>The content of one <see cref="SceneViewGame"/>: the models it gave a name to. Super reads them on several threads.</summary>
public sealed class SceneModelFiles : IContentFiles
{
    private readonly ConcurrentDictionary<string, SceneModel> _models = new(StringComparer.Ordinal);

    /// <summary>Has a model's name stand for this one from now on.</summary>
    public void Put(SceneModel model) => _models[model.Name] = model;

    public ContentKind? KindOf(string name) => _models.ContainsKey(name) ? ContentKind.Model : null;

    public IReadOnlyList<string>? List(string folder) => null;

    public byte[] Read(string name) => _models[name].Bytes;

    public string HashOf(string name) => _models[name].Hash;

    /// <summary>
    /// A model's triangles or one of its pictures. The pictures could be read when the model was. One that can't be any
    /// more, as the game is just being built again, is grey until that build's model takes its place.
    /// </summary>
    public Stream OpenObject(string hash)
    {
        foreach (var shared in _models.Values.Select(model => model.Shared))
        {
            if (shared.Triangles.TryGetValue(hash, out byte[]? triangles))
            {
                return new MemoryStream(triangles, writable: false);
            }

            if (shared.Pictures.Contains(hash) && Picture(shared.Files, hash) is { } picture)
            {
                return picture;
            }
        }

        return new MemoryStream(TextureData.FromPixels(1, 1, TextureKind.Color, [128, 128, 128, 255]).ToBytes(), writable: false);
    }

    /// <summary>A picture read whole, as it could still fail half way.</summary>
    private static MemoryStream? Picture(CookedFolder files, string hash)
    {
        try
        {
            using var stored = files.OpenObject(hash);
            byte[] read = new byte[stored.Length];
            stored.ReadExactly(read);
            return new MemoryStream(read, writable: false);
        }
        catch (Exception e) when (TextFiles.IsFailure(e))
        {
            return null;
        }
    }
}
