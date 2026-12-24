using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Properties;

/// <summary>
/// The selected entity's transform, for the form that edits it. The engine writes no schema for components yet, so the
/// transform's is written here.
/// </summary>
/// <param name="names">What's typed in the hierarchy. The keyboard is that's then, so an edit here is finished.</param>
public sealed class TransformSubject(SceneSession session, HierarchyEdits names) : IFormSubject
{
    /// <summary>What an entity can have in it, as far as the form knows.</summary>
    private static readonly FieldSchema Entity = FieldSchema.Read("""
        {
          "properties": {
            "transform": {
              "type": "object",
              "properties": {
                "position": { "$ref": "#/vector", "default": [0, 0, 0], "description": "Where it is, counted from its parent." },
                "rotation": { "$ref": "#/vector", "default": [0, 0, 0], "description": "How far it's turned round each axis, in degrees." },
                "scale": { "$ref": "#/vector", "default": [1, 1, 1], "description": "How many times its size it is along each axis." }
              }
            }
          },
          "vector": { "type": "array", "items": { "type": "number" }, "minItems": 3, "maxItems": 3 }
        }
        """);

    public object? Shown => names.Renaming is null && session is { Name: { } scene, Selected: { } entity } ? new Place(scene, entity) : null;

    /// <summary>The transform of an entity as a field, with its three vectors in it. An entity without one has it unset.</summary>
    public static FormField Field(SceneEntity entity) =>
        new(SceneTransform.Component, "Transform", Entity.Field(SceneTransform.Component)!, Values(entity), Required: false);

    public bool Holds(object shown, string path) =>
        Find(shown) is { } entity && (path == SceneTransform.Component || entity.Components.ContainsKey(SceneTransform.Component));

    public JsonElement? Value(object shown, string path)
    {
        if (Find(shown) is not { } entity || Values(entity) is not { } values)
        {
            return null;
        }

        string[] at = path.Split('.');
        return at.Length == 1 ? values : values.TryGetProperty(at[1], out var value) ? value : null;
    }

    public string SetCommand(object shown, string path, string json) => SceneValue.SetCommand(((Place)shown).Scene, ((Place)shown).Entity, path, json);

    public string UnsetCommand(object shown, string path) => SceneValue.UnsetCommand(((Place)shown).Scene, ((Place)shown).Entity, path);

    /// <summary>Nothing, as the session reads the scene again by itself.</summary>
    public void Reload()
    {
    }

    public IReadOnlyList<string> Names(FieldSchema schema) => [];

    private SceneEntity? Find(object shown) => shown is Place place && place.Scene == session.Name ? session.Scene?.Find(place.Entity) : null;

    /// <summary>
    /// The transform with three numbers for each value its file has, as a scale can be one number there. What's written
    /// wrong is what the scene view takes it for. Null for an entity with no transform.
    /// </summary>
    private static JsonElement? Values(SceneEntity entity)
    {
        if (!entity.Components.TryGetValue(SceneTransform.Component, out var written) || SceneTransform.Values(entity) is not { } values)
        {
            return null;
        }

        IEnumerable<(string, string)> members = written.ValueKind != JsonValueKind.Object ? [] : written.EnumerateObject()
            .DistinctBy(member => member.Name)
            .Select(member => (member.Name, SceneTransform.Order.Contains(member.Name) ? SceneTransform.Json(values.Named(member.Name)) : member.Value.GetRawText()));
        using var read = JsonDocument.Parse(JsonValues.Object(members), Files.JsonFiles.DocumentOptions);
        return read.RootElement.Clone();
    }

    private sealed record Place(string Scene, string Entity);
}
