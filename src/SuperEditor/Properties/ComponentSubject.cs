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
/// The selected entity's components, for the form that edits them. A path starts with the name its file has for the
/// component, such as <c>pointLight.range</c>, or <c>flame/pointLight.range</c> for one inside the scene it places. What the
/// fields can be is in the schema the game writes for its scenes. The transform's is written here, as the scene view
/// needs that one whatever a game has written.
/// </summary>
/// <param name="names">What's typed in the hierarchy. The keyboard is that's then, so an edit here is finished.</param>
/// <param name="folder">What the schema, and the files a field can name, are found through, or null with no project open.</param>
public sealed class ComponentSubject(SceneSession session, HierarchyEdits names, RecordFolder? folder = null) : IFormSubject
{
    /// <summary>What a transform can have in it, as far as the form knows, by the values it has when nothing is written.</summary>
    private static readonly ConcurrentDictionary<TransformValues, FieldSchema> Transforms = new();

    private readonly ComponentSchemas _schemas = Read(folder);

    public object? Shown => names.Renaming is null && session is { Name: { } scene, Selected: { } entity } ? new Place(scene, entity) : null;

    public string Kind => _schemas.File;

    /// <summary>Rises each time what the components can have in them is read again.</summary>
    public int Revision => _schemas.Revision;

    /// <summary>Why there are no fields but the transform's and no component to add, or null when there are.</summary>
    public string? Problem => _schemas.Problem;

    /// <summary>Reads what the components can have in them again when the game has written that anew.</summary>
    public void Refresh() => _schemas.Refresh();

    /// <summary>
    /// A component of an entity as a field with others in it, or null when what it can have isn't known. One that the
    /// entity's file doesn't write is unset, and what it has from the scene that the entity places are the defaults.
    /// </summary>
    public FormField? Field(SceneEntity entity, string component)
    {
        var under = session.Whole!.Under(entity.Path, component);
        if (IsTransform(component))
        {
            var given = under is { } known ? SceneTransform.Values(known) : TransformValues.Unchanged;
            return new(component, "Transform", Transforms.GetOrAdd(given, TransformSchema), Values(entity, component), Required: false);
        }

        if (_schemas.Of(component) is not { } schema || (Written(entity, component) is { } written && !schema.Fits(written)))
        {
            return null;
        }

        var fields = under is { } over ? _schemas.Over(component, schema, SceneComponent.AsObject(over)) : schema.Fields;
        return new(component, component, fields, Values(entity, component), Required: false);
    }

    /// <summary>
    /// The components an entity can be given: all there are but those it has, or that the scene it places gives it, and the
    /// transform, which has a button of its own.
    /// </summary>
    public IReadOnlyList<string> Addable(SceneEntity entity)
    {
        var given = session.Whole!.Given(entity.Path);
        return [.. _schemas.Names.Where(name => !IsTransform(name) && !entity.Has(name) && !given.ContainsKey(name))];
    }

    /// <summary>The least a component has to have in it, as JSON. A value that only a person can say is left out.</summary>
    public string Start(string component) => (_schemas.Of(component) is { } schema ? FieldStart.Of(schema.Fields) : null) ?? "{}";

    /// <summary>The component of an entity's file, or null when that has none, or has null to take one out of a placed scene.</summary>
    private static JsonElement? Written(SceneEntity entity, string component) =>
        entity.Components.TryGetValue(component, out var written) && written.ValueKind != JsonValueKind.Null ? written : null;

    public bool Holds(object shown, string path) =>
        Find(shown) is { } entity
        && ComponentOf(path) is var component
        && (path == component || Written(entity, component) is not null || session.Whole!.Under(entity.Path, component) is not null);

    public JsonElement? Value(object shown, string path)
    {
        string component = ComponentOf(path);
        var values = Find(shown) is { } entity ? Values(entity, component) : null;
        return path == component ? values : RecordSession.At(values, path[(component.Length + 1)..]);
    }

    /// <summary>
    /// What sets a value. A component whose file has only its main value is written as an object once it gets another
    /// field, and one that isn't there yet is begun with only that value.
    /// </summary>
    public string Command(object shown, string path, string? json)
    {
        var (scene, name) = (Place)shown;
        string component = ComponentOf(path);
        if (path != component && !IsTransform(component) && Find(shown) is { } entity)
        {
            string field = path[(component.Length + 1)..];
            var written = Written(entity, component);
            bool isShort = written is { ValueKind: not JsonValueKind.Object };
            if (field == SceneComponent.ValueField && (isShort || (written is null && _schemas.Of(component) is { IsShort: true })) && !JsonValues.IsObject(json))
            {
                return SceneValue.Command(scene, name, component, json);
            }

            if (isShort && json is not null)
            {
                string[] at = field.Split('.');
                string inside = at.Skip(1).Reverse().Aggregate(json, (value, key) => JsonValues.Object([(key, value)]));
                return SceneValue.Command(scene, name, component, JsonValues.Object([(SceneComponent.ValueField, JsonValues.Spaced(written!.Value)), (at[0], inside)]));
            }
        }

        return SceneValue.Command(scene, name, path, json);
    }

    public IReadOnlyList<string> Names(FieldSchema schema)
    {
        if (schema.Kind is FieldSchema.EntityKind or FieldSchema.SceneKind)
        {
            return schema.Kind == FieldSchema.SceneKind ? session.Names : [.. session.Scene?.All.Select(entity => entity.Path) ?? []];
        }

        // A folder can go away while it's looked through. The next look finds what's there then.
        IReadOnlyList<string> found = [];
        TextFiles.Try(() => found = folder?.Names(schema) ?? []);
        return found;
    }

    private static ComponentSchemas Read(RecordFolder? folder)
    {
        var schemas = new ComponentSchemas(folder);
        schemas.Refresh();
        return schemas;
    }

    private static bool IsTransform(string component) => ScenePath.NameOf(component) == SceneTransform.Component;

    /// <summary>The component a path is in. Its own name can have slashes in it and no dot.</summary>
    private static string ComponentOf(string path) => path.IndexOf('.') is >= 0 and var dot ? path[..dot] : path;

    private SceneEntity? Find(object shown) => shown is Place place && place.Scene == session.Name ? session.Scene?.Find(place.Entity) : null;

    /// <summary>A component as the object of its fields, or null when the entity's file has none.</summary>
    private static JsonElement? Values(SceneEntity entity, string component) =>
        Written(entity, component) is not { } written ? null
        : IsTransform(component) ? TransformOf(written)
        : SceneComponent.AsObject(written);

    /// <summary>
    /// A transform with three numbers for each value its file has, as a scale can be one number there. What's written
    /// wrong is what the scene view takes it for.
    /// </summary>
    private static JsonElement TransformOf(JsonElement written)
    {
        var values = SceneTransform.Values(written);
        IEnumerable<(string, string)> members = written.ValueKind != JsonValueKind.Object ? [] : written.EnumerateObject()
            .DistinctBy(member => member.Name)
            .Select(member => (member.Name, SceneTransform.Order.Contains(member.Name) ? SceneTransform.Json(values.Named(member.Name)) : member.Value.GetRawText()));
        return JsonFiles.Parse(JsonValues.Object(members));
    }

    private static FieldSchema TransformSchema(TransformValues normal) => FieldSchema.Read($$"""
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

    private sealed record Place(string Scene, string Entity);
}
