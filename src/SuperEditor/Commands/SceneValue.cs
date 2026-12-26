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

    /// <summary>
    /// Takes the three arguments that name a value. It refuses a scene or an entity that isn't there, and a component
    /// that can't be one. The value itself needn't be there.
    /// </summary>
    public static SceneValue Next(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        string value = call.Arguments.Next();
        string[] at = tree.At(entity);
        return new SceneValue(call.Values, tree, entity, at, KeysOf(), $"{tree.Name}: {entity} {value}");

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

            return dot >= 0 && call.Values.Get(tree.File, [.. at, value]) is not null ? [value] : ValueAt(value);
        }
    }

    /// <summary>
    /// The command that sets a value, for the parts of the window that change one, such as a field or a drag. The value
    /// is named as it is here, and <paramref name="json"/> is what it becomes, or null to take it out.
    /// </summary>
    public static string Command(string scene, string entity, string value, string? json)
    {
        string named = $"{CommandArguments.Written(scene)} {CommandArguments.Written(entity)} {CommandArguments.Written(value)}";
        return json is null ? $"scene unset {named}" : $"scene set {named} {json}";
    }

    /// <summary>Sets it, and says whether that changed anything. One inside a placed scene is refused when that has no such entity.</summary>
    public bool Set(string json)
    {
        tree.CheckInside(entity, valueAt[0]);
        return values.Set(tree.File, [.. entityAt, .. valueAt], json, Order());
    }

    /// <summary>Removes it, and says whether it was there.</summary>
    public bool Remove() => values.Remove(tree.File, [.. entityAt, .. valueAt]);

    /// <summary>
    /// The order that says where a new key goes: a component that isn't there yet goes before the entity's children, and
    /// a transform's values go in the order a transform is written in.
    /// </summary>
    private IReadOnlyList<string>? Order()
    {
        string component = valueAt[0];
        if (values.Get(tree.File, [.. entityAt, component]) is null)
        {
            return [component, SceneReader.ChildrenKey];
        }

        return ScenePath.NameOf(component) == SceneTransform.Component && valueAt.Length == 2 ? SceneTransform.Order : null;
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
            SceneReader.SceneKey => throw new CommandRefused($"{at[0]} isn't a component: it's how a scene file says which scene is placed there. Name a component, such as transform."),
            _ => at,
        };
    }
}
