using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>
/// A value of an entity in a scene file, as the scene commands name one: the scene's name, the entity's path, and a
/// component's name with a dotted path into it, such as <c>crypt door/handle transform.position</c>. A component of an
/// entity inside a placed scene is named from the one that places it, with the way there before its name, such as
/// <c>crypt torch-left flame/pointLight.range</c>, and is changed in that place only.
/// </summary>
/// <param name="tree">The scene's entities.</param>
/// <param name="entity">The entity's path.</param>
/// <param name="entityAt">The keys that lead to the entity from the top of the file.</param>
/// <param name="valueAt">The keys that lead to the value from there, the component's name first.</param>
public sealed class SceneValue(RecordedValues values, SceneTree tree, string entity, string[] entityAt, string[] valueAt, string name)
{
    /// <summary>What an answer calls it, such as <c>crypt: door/handle transform.position</c>.</summary>
    public string Name { get; } = name;

    /// <summary>The scene it's in, by name.</summary>
    public string Scene => tree.Name;

    /// <summary>The value's name in its entity, such as <c>transform.position</c>.</summary>
    public string Value => string.Join('.', valueAt);

    /// <summary>The name its file has for the component, which has a path before it for one inside a placed scene.</summary>
    public string Component => valueAt[0];

    /// <summary>The keys that lead to the value from its component. There are none when it's the whole component.</summary>
    public string[] Fields => valueAt[1..];

    /// <summary>The value as its file writes it, or null when it isn't there.</summary>
    public string? Json => IsShortValue ? ComponentJson : values.Get(tree.File, [.. entityAt, .. valueAt]);

    /// <summary>The whole component as the file writes it, or null when it isn't there.</summary>
    public string? ComponentJson => values.Get(tree.File, ComponentAt);

    /// <summary>The keys that lead to the component from the top of the file.</summary>
    public string[] ComponentAt => [.. entityAt, Component];

    /// <summary>
    /// Whether the file has only the value of the component's main field, as in <c>"model": "models/door.glb"</c>. A
    /// transform is never written so, and null takes a component out of a placed scene.
    /// </summary>
    private bool IsShort => ScenePath.NameOf(Component) != SceneTransform.Component && ComponentJson is { } json and not "null" && !JsonValues.IsObject(json);

    /// <summary>Whether it's the main field of a component that has only that written.</summary>
    private bool IsShortValue => Fields is [SceneComponent.ValueField] && IsShort;

    /// <summary>
    /// Takes the arguments that name a value: its scene, the entity or a list of several, and the value in each. It refuses
    /// a scene or an entity that isn't there, and a component that can't be one. The value itself needn't be there.
    /// </summary>
    public static IReadOnlyList<SceneValue> Next(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        var entities = call.Arguments.NextNames();
        string value = call.Arguments.Next();
        return [.. entities.Select(entity => Of(call.Values, tree, entity, value))];
    }

    /// <summary>A value of an entity, by the name a command has for it.</summary>
    public static SceneValue Of(RecordedValues values, SceneTree tree, string entity, string value)
    {
        string[] at = tree.At(entity);
        return new SceneValue(values, tree, entity, at, KeysOf(), $"{tree.Name}: {entity} {value}");

        // An entity's name can have a dot in it, such as flame.001. What's there says where the component's name ends.
        string[] KeysOf()
        {
            int slash = value.LastIndexOf(ScenePath.Separator);
            int dot = value.IndexOf('.');
            if (dot >= 0 && dot < slash && tree.HasInside(entity, value[..slash]))
            {
                string[] after = ValueAt(value[(slash + 1)..]);
                return [value[..(slash + 1)] + after[0], .. after[1..]];
            }

            return dot >= 0 && values.Get(tree.File, [.. at, value]) is not null ? [value] : ValueAt(value);
        }
    }

    /// <summary>
    /// The command that sets a value, for the parts of the window that change one, such as a field or a drag. The value
    /// is named as it is here, and <paramref name="json"/> is what it becomes, or null to take it out.
    /// </summary>
    /// <param name="entity">The entity's path, or the key that the <see cref="WholeScene"/> has for one inside a placed scene.</param>
    public static string Command(string scene, string entity, string value, string? json) =>
        Command(scene, [WholeScene.OwnerOf(entity)], WholeScene.PathInside(entity) is { } inside ? ScenePath.Join(inside, value) : value, json);

    /// <summary>The same for a value of several entities, which one command and one undo changes in them all.</summary>
    public static string Command(string scene, IReadOnlyList<string> entities, string value, string? json)
    {
        string named = $"{CommandArguments.Written(scene)} {CommandArguments.Written(entities)} {CommandArguments.Written(value)}";
        return json is null ? $"scene unset {named}" : $"scene set {named} {json}";
    }

    /// <summary>
    /// Sets it, and says whether that changed anything. One inside a placed scene is refused when that has no such entity. A
    /// component with only its main value written stays so when that's what is set, and is written as an object once
    /// another field is.
    /// </summary>
    public bool Set(string json)
    {
        tree.CheckInside(entity, Component);
        if (IsShortValue && !JsonValues.IsObject(json))
        {
            return values.Set(tree.File, ComponentAt, json);
        }

        return Fields.Length > 0 && IsShort && CanWiden()
            ? values.Set(tree.File, ComponentAt, Widened(json))
            : values.Set(tree.File, [.. entityAt, .. valueAt], json, Order());
    }

    /// <summary>
    /// Whether the field can stand beside the main one. Where the schema knows the component, it has to have both. What's
    /// inside the main value can't be set, as that's no object.
    /// </summary>
    private bool CanWiden() =>
        (Fields.Length == 1 || Fields[0] != SceneComponent.ValueField)
        && (tree.Texts.FieldsOf(Component)?.Names is not { } names || (names.Contains(SceneComponent.ValueField) && names.Contains(Fields[0])));

    /// <summary>The component as an object, with its main value and the field that's set.</summary>
    private string Widened(string json)
    {
        if (Fields is [SceneComponent.ValueField])
        {
            return JsonValues.Object([(SceneComponent.ValueField, json)]);
        }

        string main = ComponentJson!;
        string inside = Fields.Skip(1).Reverse().Aggregate(json, (value, key) => JsonValues.Object([(key, value)]));
        return JsonValues.Object([(SceneComponent.ValueField, JsonSpace.IsLines(main) ? JsonValues.Spaced(JsonFiles.Parse(main)) : main), (Fields[0], inside)]);
    }

    /// <summary>
    /// Removes it, and says whether it was there. The only value of a component is the whole of it. Over a placed scene's
    /// that one's comes back, and without one there would be nothing left, which is refused.
    /// </summary>
    public bool Remove()
    {
        if (!IsShortValue)
        {
            return values.Remove(tree.File, [.. entityAt, .. valueAt]);
        }

        return tree.Whole()?.Under(entity, Component) is not null
            ? values.Remove(tree.File, ComponentAt)
            : throw new CommandRefused($"{Name} is all that {Component} has, so there would be nothing left of it. {Command(tree.Name, entity, Component, null)} removes the component.");
    }

    /// <summary>
    /// The order that says where a new key goes: a component that isn't there yet goes before the entity's children, and
    /// a transform's values go in the order a transform is written in.
    /// </summary>
    private IReadOnlyList<string>? Order()
    {
        if (ComponentJson is null)
        {
            return [Component, SceneReader.ChildrenKey];
        }

        return ScenePath.NameOf(Component) == SceneTransform.Component && valueAt.Length == 2 ? SceneTransform.Order : null;
    }

    private static string[] ValueAt(string value)
    {
        string[] at = value.Split('.');
        if (at.Contains("") || at[0].Split(ScenePath.Separator).Contains(""))
        {
            throw new CommandRefused($"{value} doesn't name a value. A component's name comes first and a dot goes before each name in it, such as transform.position.");
        }

        return ScenePath.NameOf(at[0]) switch
        {
            SceneReader.ChildrenKey => throw new CommandRefused($"{at[0]} isn't a component: it's where a scene file keeps the entities under another. Name one of those by its path, such as door/handle."),
            SceneReader.SceneKey or SceneReader.PrefabKey => throw new CommandRefused($"{at[0]} isn't a component: it's how a scene file says which {ScenePath.NameOf(at[0])} is placed there. Name a component, such as transform."),
            _ => at,
        };
    }
}
