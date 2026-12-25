using System.Collections.Concurrent;
using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Properties;

/// <summary>
/// The selected entity's transform, for the form that edits it. The editor doesn't read the schema a game writes for its
/// components yet, so the transform's is written here.
/// </summary>
/// <param name="names">What's typed in the hierarchy. The keyboard is that's then, so an edit here is finished.</param>
public sealed class TransformSubject(SceneSession session, HierarchyEdits names) : IFormSubject
{
    /// <summary>What a transform can have in it, as far as the form knows, by the values it has when nothing is written.</summary>
    private static readonly ConcurrentDictionary<TransformValues, FieldSchema> Schemas = new();

    public object? Shown => names.Renaming is null && session is { Name: { } scene, Selected: { } entity } ? new Place(scene, entity) : null;

    /// <summary>
    /// The transform of an entity as a field, with its three vectors in it. An entity whose file writes none for it has it
    /// unset.
    /// </summary>
    /// <param name="given">The transform the entity has from the scene it places, whose values are then the defaults of its own.</param>
    public static FormField Field(SceneEntity entity, TransformValues? given) =>
        new(SceneTransform.Component, "Transform", Schemas.GetOrAdd(given ?? TransformValues.Unchanged, SchemaFor), Values(entity), Required: false);

    private static FieldSchema SchemaFor(TransformValues normal) => FieldSchema.Read($$"""
        {
          "type": "object",
          "properties": {
            "position": { "$ref": "#/vector", "default": {{SceneTransform.Json(normal.Position)}}, "description": "Where it is, counted from its parent." },
            "rotation": { "$ref": "#/vector", "default": {{SceneTransform.Json(normal.Rotation)}}, "description": "How far it's turned round each axis, in degrees." },
            "scale": { "$ref": "#/vector", "default": {{SceneTransform.Json(normal.Scale)}}, "description": "How many times its size it is along each axis." }
          },
          "vector": { "type": "array", "items": { "type": "number" }, "minItems": 3, "maxItems": 3 }
        }
        """);

    public bool Holds(object shown, string path) =>
        Find(shown) is { } entity && (path == SceneTransform.Component || session.Whole!.Scene.Find(entity.Path) is { HasTransform: true });

    public JsonElement? Value(object shown, string path) =>
        Find(shown) is not { } entity || Values(entity) is not { } values ? null
        : path == SceneTransform.Component ? values
        : values.TryGetProperty(path[(path.IndexOf('.') + 1)..], out var value) ? value : null;

    public string Command(object shown, string path, string? json) => SceneValue.Command(((Place)shown).Scene, ((Place)shown).Entity, path, json);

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
        return JsonFiles.Parse(JsonValues.Object(members));
    }

    private sealed record Place(string Scene, string Entity);
}
