using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>Moves, turns and scales entities of a scene together, for <c>scene arrange</c>.</summary>
internal static class SceneArrange
{
    private const string Such = """{ "door": { "position": [0, 0, 4], "rotation": [0, 90, 0], "scale": 2 } }""";

    /// <summary>
    /// Writes the values of the transforms of several entities, so that one undo takes a drag of them all back. One with no
    /// transform gets one. One inside a placed scene is changed in that place only. Everything is checked before anything is changed.
    /// </summary>
    public static CommandResult Run(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string json = call.Arguments.Json();
        if (!JsonValues.IsObject(json) || JsonFiles.Parse(json).EnumerateObject().ToList() is not { Count: > 0 } entities)
        {
            throw new CommandRefused($"{json} doesn't say where any entity goes. That's one JSON object with each entity by its path, such as {Such}.");
        }

        var scene = tree.Read();
        var written = new List<(string Own, string Component, string Entity, string Name, string[] At, string Json)>();
        foreach (var entity in entities)
        {
            // Looking a path up in the scene is much quicker than going down the file for it, and going down says what's wrong.
            var (own, inside) = scene?.Find(entity.Name) is null ? tree.Reach(entity.Name) : (entity.Name, null);
            string component = ScenePath.Join(inside ?? "", SceneTransform.Component);
            string[] at = [SceneReader.EntitiesKey, .. SceneTree.KeysTo(own), component];
            written.AddRange(Values(tree, entity).Select(value => (own, component, entity.Name, value.Name, (string[])[.. at, value.Name], JsonValues.Spaced(value.Value))));
        }

        // What's there already is changed in one reading of the file, however many entities there are.
        var before = call.Values.GetEach(tree.File, written.Select(value => value.At));
        var other = written.Zip(before, (value, was) => (Value: value, Was: was)).Where(value => !JsonValues.Same(value.Was, value.Value.Json)).ToList();
        call.Values.SetEach(tree.File, [.. other.Where(value => value.Was is not null).Select(value => ((IReadOnlyList<string>)value.Value.At, value.Value.Json))]);
        foreach (var (value, _) in other.Where(value => value.Was is null))
        {
            SceneValue.Of(call.Values, tree, value.Own, $"{value.Component}.{value.Name}").Set(value.Json);
        }

        string[] names = [.. (other.Count == 0 ? written : other.Select(value => value.Value)).Select(value => value.Entity).Distinct()];
        return new CommandResult(true, $"{tree.Name}: {Wording.Listed(names)} {(names.Length == 1 ? "is" : "are")} {(other.Count == 0 ? "there already" : "arranged")}.");
    }

    /// <summary>What's written for an entity, with each value checked.</summary>
    private static IEnumerable<JsonProperty> Values(SceneTree tree, JsonProperty entity)
    {
        string name = $"{tree.Name}: {entity.Name}";
        if (entity.Value.ValueKind != JsonValueKind.Object || !entity.Value.EnumerateObject().Any())
        {
            throw new CommandRefused($"{name} is given nothing to change. It takes a position, a rotation or a scale, as in {Such}.");
        }

        foreach (var value in entity.Value.EnumerateObject())
        {
            if (!SceneTransform.Order.Contains(value.Name))
            {
                throw new CommandRefused($"{name} can't be given {CommandArguments.Written(value.Name)}. It takes a position, a rotation or a scale, as in {Such}.");
            }

            bool fits = SceneTransform.Vector(entity.Value, value.Name) is not null || (value.Name == SceneTransform.Scale && SceneTransform.Number(value.Value) is not null);
            if (!fits)
            {
                string takes = value.Name == SceneTransform.Scale ? "one number, or three such as [1, 2, 1]" : "three numbers, such as [1, 0, 2]";
                throw new CommandRefused($"{name} can't have the {value.Name} {JsonValues.Spaced(value.Value)}. It's {takes}.");
            }
        }

        return entity.Value.EnumerateObject();
    }
}
