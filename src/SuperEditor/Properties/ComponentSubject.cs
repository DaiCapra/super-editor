using System.Collections.Concurrent;
using System.Text.Json;
using SuperEditor.Checking;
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
/// <param name="check">What found mistakes in the scenes, or null where nothing looks for them.</param>
public sealed class ComponentSubject(SceneSession session, HierarchyEdits names, RecordFolder? folder = null, ContentCheck? check = null) : IFormSubject
{
    /// <summary>What a transform can have in it, as far as the form knows, by the values it has when nothing is written.</summary>
    private static readonly ConcurrentDictionary<TransformValues, FieldSchema> Transforms = new();

    private readonly ComponentSchemas _schemas = Read(folder);

    /// <summary>What found mistakes in the scenes, or null where nothing looks for them.</summary>
    public ContentCheck? Check { get; } = check;

    public object? Shown => names.Renaming is null && session is { Name: { } scene, Selected: { } selected } ? new Place(scene, WholeScene.OwnerOf(selected), selected) : null;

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
    /// <param name="bare">Whether what it's over is left out, as to begin a change with nothing in it.</param>
    public FormField? Field(SceneEntity entity, string component, bool bare = false)
    {
        var under = bare ? null : session.Whole!.Under(entity.Path, component);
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

    /// <summary>
    /// The components of the entities inside the scene that an entity places which it doesn't change yet, each by its path,
    /// such as <c>flame/pointLight</c>. One with no fields has nothing to change.
    /// </summary>
    public IReadOnlyList<string> Changeable(SceneEntity entity) =>
    [
        .. from inside in session.Whole!.AllInside(entity.Path)
           from component in inside.Entity.Components.Keys.Order(StringComparer.OrdinalIgnoreCase)
           let path = ScenePath.Join(inside.Path, component)
           where !entity.Has(path) && Field(entity, path) is { Schema.Names.Count: > 0 }
           select path,
    ];

    /// <summary>The components that something inside a placed scene can be given in that place: all there are but those it has, and the transform.</summary>
    /// <param name="key">Its key in the <see cref="WholeScene"/>.</param>
    public IReadOnlyList<string> AddableInside(string key) =>
        session.Whole!.Scene.Find(key) is { } inside ? [.. _schemas.Names.Where(name => !IsTransform(name) && !inside.Has(name))] : [];

    /// <summary>
    /// What an entity can take out of the scene it places: the entities inside, and the components that scene gives them and
    /// the entity itself. A component that's only written here is removed instead, and one with the path of an entity can't be named.
    /// </summary>
    public IReadOnlyList<string> Removable(SceneEntity entity)
    {
        var whole = session.Whole!;
        var inside = whole.AllInside(entity.Path).ToList();
        var entities = inside.Select(one => one.Path).Concat(whole.TakenOut(entity.Path).Select(one => one.Name)).ToHashSet(StringComparer.Ordinal);
        return
        [
            .. whole.Given(entity.Path).Keys.Order(StringComparer.OrdinalIgnoreCase).Where(name => !entities.Contains(name) && !IsTakenOut(entity, name)),
            .. inside.SelectMany(one => one.Entity.Components.Keys.Order(StringComparer.OrdinalIgnoreCase)
                .Select(name => ScenePath.Join(one.Path, name))
                .Where(path => !entities.Contains(path) && (!entity.Has(path) || whole.Under(entity.Path, path) is not null))
                .Prepend(one.Path)),
        ];
    }

    /// <summary>Whether an entity has null for a key, which takes that out of the scene it places. Without a scene it's a mistake.</summary>
    public static bool IsTakenOut(SceneEntity entity, string key) =>
        entity.PlacedScene is not null && entity.Components.TryGetValue(key, out var written) && written.ValueKind == JsonValueKind.Null;

    /// <summary>The least a component has to have in it, as JSON. A value that only a person can say is left out.</summary>
    public string Start(string component) => component == SceneCameraComponent.Name ? SceneCameraComponent.Start : (_schemas.Of(component) is { } schema ? FieldStart.Of(schema.Fields) : null) ?? "{}";

    /// <summary>The component of an entity's file, or null when that has none, or has null to take one out of a placed scene.</summary>
    private static JsonElement? Written(SceneEntity entity, string component) =>
        entity.Components.TryGetValue(component, out var written) && written.ValueKind != JsonValueKind.Null ? written : null;

    public bool Holds(object shown, string path) =>
        Find(shown) is { } entity
        && ComponentOf(entity, path) is var component
        && (path == component || Written(entity, component) is not null || session.Whole!.Under(entity.Path, component) is not null);

    public JsonElement? Value(object shown, string path)
    {
        if (Find(shown) is not { } entity)
        {
            return null;
        }

        string component = ComponentOf(entity, path);
        var values = Values(entity, component);
        return path == component ? values : RecordSession.At(values, path[(component.Length + 1)..]);
    }

    /// <summary>A component that a placed scene gives has another form once the entity's file writes something for it.</summary>
    public bool Stays(object shown, string path) =>
        Find(shown) is { } entity && ComponentOf(entity, path) is var component && (component == SceneTransform.Component || Written(entity, component) is not null);

    /// <summary>The scene view shows a transform and a light's range while they're tried, and a running game shows any value.</summary>
    public void Try(object shown, string path, string? json)
    {
        if (json is null || Find(shown) is not { } entity || Tried(entity, path, json) is not { } tried)
        {
            session.StopTrying();
        }
        else if (tried.Component != SceneTransform.Component)
        {
            session.Try([tried]);
        }
        else if (tried is var (key, _, name, _) && SceneTransform.Order.Contains(name) && SceneTransform.Vector(JsonFiles.Parse($$"""{ "{{name}}": {{json}} }"""), name) is { } value)
        {
            session.Try(key, name, value);
        }
        else
        {
            session.StopTrying();
        }
    }

    /// <summary>
    /// A value that's tried for an entity of the scene, by the entity it's of, which can be one inside the scene that this one
    /// places. Null for a component as a whole, and when there's no such entity.
    /// </summary>
    public TriedField? Tried(SceneEntity entity, string path, string json) =>
        ComponentOf(entity, path) is var component && path != component
        && (ScenePath.ParentOf(component) is { } inside ? session.Whole!.KeyOf(entity.Path, inside) : entity.Path) is { } key
            ? new TriedField(key, ScenePath.NameOf(component), path[(component.Length + 1)..], json)
            : null;

    /// <summary>
    /// What sets a value. A component whose file has only its main value is written as an object once it gets another
    /// field, and one that isn't there yet is begun with only that value.
    /// </summary>
    public string Command(object shown, string path, string? json)
    {
        var (scene, name, _) = (Place)shown;
        if (Find(shown) is { } entity && ComponentOf(entity, path) is var component && path != component && !IsTransform(component))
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
        if (schema.AmongScenes(session.Names) is { } scenes)
        {
            return scenes;
        }

        if (schema.Kind == FieldSchema.EntityKind)
        {
            return [.. session.Scene?.All.Select(entity => entity.Path) ?? []];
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

    /// <summary>
    /// The component a path is in. The way to it can have dots in it as well as slashes, as an entity's name can, so it's the
    /// longest key of the entity that the path starts with, and up to the first dot when it has none.
    /// </summary>
    private static string ComponentOf(SceneEntity entity, string path) =>
        entity.Components.Keys.Where(key => path == key || (path.StartsWith(key, StringComparison.Ordinal) && path[key.Length] == '.')).MaxBy(key => key.Length)
        ?? (path.IndexOf('.', path.LastIndexOf(ScenePath.Separator) + 1) is >= 0 and var dot ? path[..dot] : path);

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

    /// <summary>What shows: the entity that's edited, and what's selected, which can be something inside what it places.</summary>
    private sealed record Place(string Scene, string Entity, string Selected);
}
