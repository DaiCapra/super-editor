using System.Numerics;
using Rendition;
using Super;

namespace SuperEditor.SceneView;

/// <summary>A model that was read whole, so that nothing about it can fail any more once it's shown.</summary>
/// <param name="Name">Its name in the game's content, such as <c>props/log.glb</c>.</param>
/// <param name="Bytes">The cooked model, with its textures in it.</param>
/// <param name="Center">The middle of the box round it.</param>
/// <param name="Radius">How far it reaches from there, whichever way it's turned.</param>
public sealed record ModelPreviewData(string Name, byte[] Bytes, Vector3 Center, float Radius)
{
    /// <summary>
    /// Reads a model from a folder of cooked content, which takes a moment for a big one. When there's none, or it can't
    /// be read, what's thrown says why to a person.
    /// </summary>
    public static ModelPreviewData Read(string content, string name)
    {
        IContentFiles files = new CookedFolder(content);
        if (files.KindOf(name) != ContentKind.Model)
        {
            throw new FileNotFoundException("The game's last build doesn't have this model. Play the game to see it here.");
        }

        using var stream = files.Open(name);
        var model = ModelFile.Read(stream, name, Texture, files.OpenObject);

        // The game's own surface shaders aren't among the editor's. Without them the model is drawn as any other is.
        Array.Clear(model.MaterialShaders);

        var points = model.Vertices.Select(vertex => vertex.Position);
        if (points.Distinct().Take(2).Count() < 2)
        {
            throw new InvalidDataException("There's nothing to see in this model.");
        }

        var center = (points.Aggregate(Vector3.Min) + points.Aggregate(Vector3.Max)) / 2f;
        return new ModelPreviewData(name, model.ToBytes(), center, points.Max(point => Vector3.Distance(point, center)));

        TextureData Texture(string hash)
        {
            using var texture = files.OpenObject(hash);
            return TextureData.Read(texture, name);
        }
    }
}
