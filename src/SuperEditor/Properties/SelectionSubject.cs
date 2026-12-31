using System.Text.Json;
using SuperEditor.Browser;
using SuperEditor.Checking;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Properties;

/// <summary>Several entities of a scene that are selected together, in the scene's order. Two with the same entities are the same.</summary>
public sealed record SelectedEntities(string Scene, IReadOnlyList<string> Paths)
{
    public bool Equals(SelectedEntities? other) => other is not null && Scene == other.Scene && Paths.SequenceEqual(other.Paths);

    public override int GetHashCode() => HashCode.Combine(Scene, Paths.Count, Paths[0]);
}

/// <summary>
/// What the form of the properties edits: the selected entity, by <see cref="ComponentSubject"/>, or several as one. An edit
/// of several is one command that names them all. It also knows what Super adds to an entity by itself, and where in an
/// entity a mistake is that a check found.
/// </summary>
public sealed class SelectionSubject(SceneSession session, ComponentSubject components) : IFormSubject
{
    private const string Axes = "xyz";

    private readonly IFormSubject _one = components;

    /// <summary>The components of the entities that were asked for as one, and what they were made of.</summary>
    private readonly Dictionary<string, (FormField Field, IReadOnlySet<string> Mixed)?> _shared = new(StringComparer.Ordinal);
    private (int, int, SelectedEntities?) _sharedOf;

    /// <summary>Schemas with other defaults, by those. So a field's schema stays the same object between two frames.</summary>
    private readonly Dictionary<(FieldSchema Schema, string Defaults), FieldSchema> _over = [];
    private int _overOf;

    private (IReadOnlyList<string> Selection, int Revision, SelectedEntities? Several)? _several;
    private (IReadOnlyList<ContentProblem> Of, int Scene, int Schemas, object? Shown)? _placedOf;
    private (IReadOnlyList<(string Path, string Text, string? Fix)> InFields, IReadOnlyList<ContentProblem> Others) _placed = ([], []);

    /// <summary>The components of one entity, and which there are.</summary>
    public ComponentSubject Components => components;

    /// <summary>The selected entities when there are several, or null.</summary>
    public SelectedEntities? Several
    {
        get
        {
            if (_several is not { } known || !ReferenceEquals(known.Selection, session.Selection) || known.Revision != session.Revision)
            {
                string[] paths = session.Selection.Count > 1 && session.Scene is { } scene
                    ? [.. scene.All.Select(entity => entity.Path).Where(session.IsSelected)]
                    : [];
                _several = known = (session.Selection, session.Revision, paths.Length > 1 ? new SelectedEntities(session.Name!, paths) : null);
            }

            return known.Several;
        }
    }

    /// <summary>Another number each time the values or the fields may be others.</summary>
    public (int Scene, int Schemas) Revision => (session.Revision, components.Revision);

    public object? Shown => _one.Shown is not { } one ? null : Several is { } several ? several : new Single(session.Name!, WholeScene.OwnerOf(session.Selected!), one);

    public string Kind => _one.Kind;

    public int References => _one.References;

    /// <summary>What's wrong in the fields of the one entity that shows. The rest is in <see cref="Others"/>.</summary>
    public IEnumerable<(string Path, string Text, string? Fix)> Problems => Placed().InFields;

    /// <summary>What's wrong with what shows that has no place in the form, such as with the entity itself, and everything that is with several.</summary>
    public IReadOnlyList<ContentProblem> Others => Placed().Others;

    /// <summary>What Super adds to an entity by itself, as something it has needs it.</summary>
    public IReadOnlyList<AddedComponent> Added(SceneEntity entity)
    {
        var added = AddedComponents.To(Has(entity));
        return added.Count == 0 ? added : [.. added.Where(one => !entity.Has(one.Name))];
    }

    /// <summary>
    /// A component of an entity as a field with others in it, as <see cref="ComponentSubject.Field"/> gives it. One that Super
    /// adds has what it's added with as the defaults.
    /// </summary>
    public FormField? Field(SceneEntity entity, string component)
    {
        var field = components.Field(entity, component);
        return field is not null && Added(entity).FirstOrDefault(one => one.Name == component) is { HasValues: true } added
            ? field with { Schema = Over(field.Schema, added.Values.GetRawText()) }
            : field;
    }

    /// <summary>The entities that are there, of several.</summary>
    public IReadOnlyList<SceneEntity> In(SelectedEntities several) =>
        several.Scene == session.Name && session.Scene is { } scene ? [.. several.Paths.Select(scene.Find).OfType<SceneEntity>()] : [];

    /// <summary>
    /// The components that any of the entities has, whether its file writes them, the scene it places gives them or Super adds
    /// them, and whether all have them. They're in the order the entities have them.
    /// </summary>
    public IReadOnlyList<(string Name, bool InAll)> Having(SelectedEntities several)
    {
        var each = In(several).Select(HasOrGets).ToList();
        return [.. each.SelectMany(names => names).Distinct().Select(name => (name, each.All(names => names.Contains(name))))];
    }

    /// <summary>A component of several entities as one field with others in it, or null when what it can have isn't known for all of them.</summary>
    public FormField? Field(SelectedEntities several, string component) => Shared(several, component)?.Field;

    /// <summary>Whether the scene's own file writes a value for any of the entities.</summary>
    public bool IsWritten(SelectedEntities several, string path) =>
        In(several) is var entities && ComponentOf(entities, path) is var component
        && entities.Any(entity => path == component ? Written(entity, component) is not null : Writes(entity, component, Inside(component, path)));

    /// <summary>The components that can be added to those of the entities that don't have them.</summary>
    public IReadOnlyList<string> Addable(SelectedEntities several)
    {
        var addable = In(several).SelectMany(Addable).ToHashSet(StringComparer.Ordinal);
        return [.. addable.Order(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>The components that can be added to an entity. One that Super has added is changed instead.</summary>
    public IReadOnlyList<string> Addable(SceneEntity entity)
    {
        var added = Added(entity);
        return [.. components.Addable(entity).Where(name => added.All(one => one.Name != name))];
    }

    /// <summary>
    /// A number of the transform of several entities, such as <c>transform.position.x</c>. Each can be named by itself here, as
    /// the others of the same vector may differ, and an edit of one leaves those as they are.
    /// </summary>
    public FormField Number(FormField vector, int axis)
    {
        string path = $"{vector.Path}.{Axes[axis]}";
        var same = Several is { } several ? Value(several, path) : null;
        return new FormField(path, $"{vector.Label} {char.ToUpperInvariant(Axes[axis])}", vector.Schema.Items!, same, Required: false) { Mixed = same is null, Row = vector.Path };
    }

    public bool Holds(object shown, string path) => shown switch
    {
        SelectedEntities several => In(several) is { Count: > 0 } entities && ComponentOf(entities, path) is var component
            && (path == component || entities.All(entity => HasOrGets(entity).Contains(component))),
        Single one => _one.Holds(one.One, path) || (Find(one) is { } entity && Added(entity).Any(added => IsIn(path, added.Name))),
        _ => false,
    };

    public bool Mixed(object shown, string path)
    {
        if (shown is not SelectedEntities several)
        {
            return shown is Single one && _one.Mixed(one.One, path);
        }

        if (AxisOf(path) is not null)
        {
            return Value(several, path) is null;
        }

        string component = ComponentOf(In(several), path);
        return path != component && Shared(several, component)?.Mixed.Contains(Inside(component, path)) == true;
    }

    public JsonElement? Value(object shown, string path)
    {
        if (shown is not SelectedEntities several)
        {
            return shown is Single one ? _one.Value(one.One, path) : null;
        }

        var entities = In(several);
        if (AxisOf(path) is var (name, axis))
        {
            float[] numbers = [.. entities.Select(entity => Transform(entity).Named(name)[axis]).Distinct()];
            return numbers.Length == 1 ? JsonSerializer.SerializeToElement(numbers[0]) : null;
        }

        string component = ComponentOf(entities, path);
        if (path == component)
        {
            // Until all of them write it, there's something to add.
            return entities.All(entity => Written(entity, component) is not null) ? Shared(several, component)?.Field.Set : null;
        }

        return RecordSession.At(Shared(several, component)?.Field.Set, Inside(component, path));
    }

    public string Command(object shown, string path, string? json) => shown is SelectedEntities several
        ? CommandFor(several, path, json)
        : CommandFor((Single)shown, path, json);

    /// <summary>One component's form is another one once a file writes it, but for the transform's.</summary>
    public bool Stays(object shown, string path) => shown is SelectedEntities several
        ? IsIn(path, SceneTransform.Component) || (In(several) is var entities && ComponentOf(entities, path) is var component && entities.Any(entity => Written(entity, component) is not null))
        : shown is Single one && _one.Stays(one.One, path);

    /// <summary>The scene view shows the transforms of several while a number of all of them is tried, and a running game shows any value.</summary>
    public void Try(object shown, string path, string? json)
    {
        if (shown is Single one)
        {
            _one.Try(one.One, path, json);
        }
        else if (json is null || shown is not SelectedEntities several)
        {
            session.StopTrying();
        }
        else if (AxisOf(path) is var (name, axis))
        {
            session.Try(In(several).ToDictionary(entity => entity.Path, entity => With(entity, name, axis, json)));
        }
        else
        {
            session.Try([.. In(several).Select(entity => components.Tried(entity, path, json)).OfType<TriedField>()]);
        }
    }

    /// <summary>Has the content checked again, as only that can tell whether nothing is wrong any more.</summary>
    public void Fixed() => components.Check?.CheckAgain();

    public void Reload() => _one.Reload();

    public IReadOnlyList<string> Names(FieldSchema schema) => _one.Names(schema);

    public string? NameOf(FieldSchema schema, CarriedFile file) => _one.NameOf(schema, file);

    public ReferredRecord? Referred(FieldSchema schema, string id) => _one.Referred(schema, id);

    public int Users(ReferredRecord record) => _one.Users(record);

    /// <summary>
    /// What sets a value of one entity. A component that Super added and that can't be written without some of its values gets
    /// those too, with what it was added with.
    /// </summary>
    private string CommandFor(Single one, string path, string? json)
    {
        if (json is not null && Find(one) is { } entity && Added(entity).FirstOrDefault(known => IsIn(path, known.Name)) is { HasValues: true } added && path != added.Name)
        {
            string[] at = Inside(added.Name, path).Split('.');
            string inside = at.Skip(1).Reverse().Aggregate(json, (value, key) => JsonValues.Object([(key, value)]));
            var others = added.Values.EnumerateObject().Where(member => member.Name != at[0]).Select(member => (member.Name, JsonValues.Spaced(member.Value)));
            return SceneValue.Command(one.Scene, one.Entity, added.Name, JsonValues.Object([.. others, (at[0], inside)]));
        }

        return _one.Command(one.One, path, json);
    }

    /// <summary>
    /// What sets a value of several entities, as one command. A number of a vector is sent with the others that each entity
    /// has, so those needn't be the same ones.
    /// </summary>
    private string CommandFor(SelectedEntities several, string path, string? json)
    {
        var entities = In(several);
        if (json is not null && AxisOf(path) is var (name, axis))
        {
            string[] vectors = [.. entities.Select(entity => SceneTransform.Json(With(entity, name, axis, json).Named(name)))];
            return vectors.Distinct().Count() == 1
                ? Line(entities, $"{SceneTransform.Component}.{name}", vectors[0])
                : $"scene arrange {CommandArguments.Written(several.Scene)} {JsonValues.Object(entities.Zip(vectors, (entity, vector) => (entity.Path, JsonValues.Object([(name, vector)]))))}";
        }

        string component = ComponentOf(entities, path);
        if (json is null)
        {
            // One that doesn't write it has nothing to take out, which a command would refuse.
            return Line(entities.Where(entity => path == component ? entity.Has(component) : Writes(entity, component, Inside(component, path))), path, null);
        }

        if (path == component)
        {
            // Adding it leaves what the ones have that have it already.
            return Line(entities.Where(entity => !HasOrGets(entity).Contains(component)), path, json);
        }

        return Line(entities, path, json);

        string Line(IEnumerable<SceneEntity> of, string value, string? to)
        {
            string[] paths = [.. of.Select(entity => entity.Path)];
            return SceneValue.Command(several.Scene, paths.Length > 0 ? paths : several.Paths, value, to);
        }
    }

    /// <summary>What an entity's file writes for a component, or null when that's nothing, or null to take it out.</summary>
    private static JsonElement? Written(SceneEntity entity, string component) =>
        entity.Components.TryGetValue(component, out var written) && written.ValueKind != JsonValueKind.Null ? written : null;

    private static bool Writes(SceneEntity entity, string component, string field) =>
        Written(entity, component) is { } written && RecordSession.At(SceneComponent.AsObject(written), field) is not null;

    /// <summary>The components an entity has by its file and by the scene it places.</summary>
    private HashSet<string> Has(SceneEntity entity)
    {
        var has = entity.Components.Where(component => component.Value.ValueKind != JsonValueKind.Null).Select(component => component.Key).ToHashSet(StringComparer.Ordinal);
        has.UnionWith(session.Whole!.Given(entity.Path).Keys.Where(name => !entity.Has(name)));
        return has;
    }

    private HashSet<string> HasOrGets(SceneEntity entity) => [.. Has(entity), .. Added(entity).Select(added => added.Name)];

    /// <summary>The numbers of an entity's transform as they are, whatever they come from.</summary>
    private TransformValues Transform(SceneEntity entity) =>
        session.Whole!.Scene.Find(entity.Path) is { } whole && SceneTransform.Values(whole) is { } values ? values : TransformValues.Unchanged;

    private TransformValues With(SceneEntity entity, string name, int axis, string json)
    {
        var values = Transform(entity);
        var vector = values.Named(name);
        vector[axis] = JsonFiles.Parse(json).GetSingle();
        return values.With(name, vector);
    }

    /// <summary>Which number of the transform a path is of, or null for any other path.</summary>
    private static (string Name, int Axis)? AxisOf(string path) =>
        path.Split('.') is [SceneTransform.Component, var name, [var axis]] && SceneTransform.Order.Contains(name) && Axes.Contains(axis) ? (name, Axes.IndexOf(axis)) : null;

    private static bool IsIn(string path, string component) =>
        path == component || (path.StartsWith(component, StringComparison.Ordinal) && path[component.Length] == '.');

    /// <summary>The rest of a path after the component it's in, such as <c>falloff.start</c>.</summary>
    private static string Inside(string component, string path) => path[(component.Length + 1)..];

    /// <summary>The component a path is in: the longest name that any of the entities has it by, or up to the first dot after the way there.</summary>
    private string ComponentOf(IReadOnlyList<SceneEntity> entities, string path) =>
        entities.SelectMany(entity => entity.Components.Keys).Where(key => IsIn(path, key)).MaxBy(key => key.Length)
        ?? (path.IndexOf('.', path.LastIndexOf(ScenePath.Separator) + 1) is >= 0 and var dot ? path[..dot] : path);

    private SceneEntity? Find(Single one) => one.Scene == session.Name ? session.Scene?.Find(one.Entity) : null;

    private (FormField Field, IReadOnlySet<string> Mixed)? Shared(SelectedEntities several, string component)
    {
        var now = (session.Revision, components.Revision, several);
        if (_sharedOf != now)
        {
            _sharedOf = now;
            _shared.Clear();
        }

        if (!_shared.TryGetValue(component, out var shared))
        {
            _shared[component] = shared = Share(In(several), component);
        }

        return shared;
    }

    private (FormField Field, IReadOnlySet<string> Mixed)? Share(IReadOnlyList<SceneEntity> entities, string component)
    {
        var fields = entities.Select(entity => Field(entity, component)).OfType<FormField>().ToList();
        if (fields.Count == 0 || fields.Count < entities.Count)
        {
            return null;
        }

        var common = SharedComponent.Of(fields);
        var schema = fields[0].Schema;
        if (fields.Any(field => !ReferenceEquals(field.Schema, schema)))
        {
            schema = Over(schema, common.Defaults.GetRawText());
        }

        return (new FormField(component, fields[0].Label, schema, fields.Any(field => field.Set is not null) ? common.Values : null, Required: false), common.Mixed);
    }

    private FieldSchema Over(FieldSchema schema, string defaults)
    {
        if (_overOf != components.Revision)
        {
            _overOf = components.Revision;
            _over.Clear();
        }

        if (!_over.TryGetValue((schema, defaults), out var over))
        {
            _over[(schema, defaults)] = over = schema.Over(JsonFiles.Parse(defaults));
        }

        return over;
    }

    /// <summary>The mistakes of the last check in what shows, those with a place in the form and the others.</summary>
    private (IReadOnlyList<(string Path, string Text, string? Fix)> InFields, IReadOnlyList<ContentProblem> Others) Placed()
    {
        if (components.Check is not { Problems: { Count: > 0 } problems } check || session is not { Name: { } scene, Folder: { } folder, Selected: { } selected })
        {
            return ([], []);
        }

        object shown = (object?)Several ?? selected;
        if (_placedOf is not { } known || !ReferenceEquals(known.Of, problems) || (known.Scene, known.Schemas) != Revision || !Equals(known.Shown, shown))
        {
            _placedOf = (problems, session.Revision, components.Revision, shown);
            string file = ProjectFolder.Of(folder).NameOf(folder.FileOf(scene));
            var found = check.Of(file).Where(problem => problem.Entity is { } entity && (Several is { } several ? several.Paths.Contains(entity) : entity == selected)).ToList();
            var placed = found.Select(problem => (Problem: problem, Path: Several is null ? PlaceOf(problem, session.Scene?.Find(selected)) : null)).ToList();
            _placed = (
                [.. placed.Where(one => one.Path is not null).Select(one => (one.Path!, one.Problem.Text, one.Problem.Fix))],
                [.. placed.Where(one => one.Path is null).Select(one => one.Problem)]);
        }

        return _placed;
    }

    /// <summary>
    /// The path of the field that shows what a mistake is in, or of its component when no field does, or null when there's no
    /// form of that either.
    /// </summary>
    private string? PlaceOf(ContentProblem problem, SceneEntity? entity)
    {
        if (entity is null || SceneCheck.PartOf(problem, entity) is not ({ } component, var inside) || Written(entity, component) is null || Field(entity, component) is not { } field)
        {
            return null;
        }

        return inside is not null && (problem with { Field = inside }).ShowsIn(field.Schema) && Applies(field, inside.Split('.', '[')[0]) ? $"{component}.{inside}" : component;
    }

    /// <summary>Whether a field has a row, which one that means nothing with what the others are has only when it's set.</summary>
    private static bool Applies(FormField component, string name)
    {
        var values = component.Set ?? ComponentForm.Unwritten;
        bool isSet = values.TryGetProperty(name, out var set);
        var schema = component.Schema.Field(name)!;
        return isSet || FieldForm.Applies(new FormField(name, name, schema, null, component.Schema.Requires(name)), component.Schema, values);
    }

    /// <summary>One entity, with what it is to <see cref="ComponentSubject"/>.</summary>
    private sealed record Single(string Scene, string Entity, object One);
}
