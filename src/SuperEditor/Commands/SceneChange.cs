using System.Text.Json;
using SuperEditor.Files;

namespace SuperEditor.Commands;

/// <summary>Sets several values of an entity in a scene file together, for <c>scene change</c>.</summary>
internal static class SceneChange
{
    private const string Such = """{ "pointLight.range": 4, "transform.position": [1, 0, 2] }""";

    /// <summary>Writes the values, so that one undo takes them all back. When one is refused, none is changed.</summary>
    public static CommandResult Run(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        string json = call.Arguments.Json();
        if (!JsonValues.IsObject(json) || JsonFiles.Parse(json).EnumerateObject().ToList() is not { Count: > 0 } values)
        {
            throw new CommandRefused($"{json} doesn't say what changes. That's one JSON object with each value by its name, such as {Such}.");
        }

        string[] changed = [.. values.Where(value => SceneValue.Of(call.Values, tree, entity, value.Name).Set(JsonValues.Spaced(value.Value))).Select(value => value.Name)];
        return new CommandResult(true, changed.Length == 0
            ? $"{tree.Name}: {entity} has {(values.Count == 1 ? "that" : "those")} already."
            : $"{tree.Name}: {Wording.Listed(changed)} of {entity} {(changed.Length == 1 ? "is" : "are")} changed.");
    }
}
