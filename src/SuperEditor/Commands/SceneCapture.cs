using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>Saves the running game's entities as a scene file, for <c>scene capture</c> and <c>scene bring</c>.</summary>
internal static class SceneCapture
{
    private const string Step = NewScene.Step;

    /// <summary>Makes a scene out of the running game's entities. The game is asked last, once there's a place to put them.</summary>
    public static CommandResult Run(CommandCall call)
    {
        string scene = call.Arguments.Next();
        call.Arguments.End();
        if (SceneNames.IsPrefab(scene))
        {
            throw new CommandRefused($"A running game is a scene, and not a prefab. Name it {SceneNames.Plain(scene)}.");
        }

        string file = NewScene.FileOf(call, scene);
        var game = Running(call);
        var captured = game.Capture();
        if (SceneReader.Read(captured.Scene).Scene is not { } read || !JsonFiles.Parse(captured.Scene).TryGetProperty(SceneReader.EntitiesKey, out var entities))
        {
            throw NoScene();
        }

        call.Values.SetText(file, NewScene.Text(call, scene, Entities(entities, Step)));

        int count = Count(read.Entities);
        return new CommandResult(true, $"{scene} has {(count == 1 ? "the one entity" : $"the {count} entities")} of the running game, in {file}." + LeftOut(captured));
    }

    /// <summary>Adds an entity of the running game to a scene, with what's under it, for <c>scene bring</c>.</summary>
    public static CommandResult Bring(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string id = call.Arguments.Next();
        string to = call.Arguments.Next();
        call.Arguments.End();
        var captured = Running(call).Capture(id);
        if (SceneReader.Read(captured.Scene).Scene is not { Entities: [var only] })
        {
            throw NoScene();
        }

        string json = Entity(JsonFiles.Parse(captured.Scene).GetProperty(SceneReader.EntitiesKey).GetProperty(only.Path), "");
        SceneCommands.CheckEntity(call, tree, json);
        tree.Add(to, json);

        // What in it names itself, or something under it, has the paths of the file it came in.
        tree.ChangeTexts(new EntityMove(tree.Name, only.Path, to).Moved, to);
        return new CommandResult(true, $"{tree.Name}: {to} is added, as {id} is in the running game." + LeftOut(captured));
    }

    private static IRunningGame Running(CommandCall call) =>
        call.Running ?? throw new CommandRefused("No game is running here. Play it in the editor, and run this there.");

    private static CommandRefused NoScene() => new("The game answered with something that isn't a scene.");

    /// <summary>What the game has and the file doesn't, on lines of their own, or nothing.</summary>
    private static string LeftOut(GameCapture captured) => Wording.Lines(
        "It doesn't have these, as no scene file can:",
        [.. captured.LeftOut.Select(left => $"{left.What} of {(left.Entities == 1 ? "one entity" : $"{left.Entities} entities")}: it {left.Why.TrimEnd('.')}.")]);

    /// <summary>Entities by name, each over several lines as people write them in a scene file.</summary>
    /// <param name="indent">What the line that this starts on is indented by.</param>
    private static string Entities(JsonElement entities, string indent) =>
        Lines(entities, indent, entity => Entity(entity.Value, indent + Step));

    private static string Entity(JsonElement entity, string indent) => Lines(entity, indent, part =>
        part.Name == SceneReader.ChildrenKey ? Entities(part.Value, indent + Step) : JsonValues.Spaced(part.Value));

    private static string Lines(JsonElement members, string indent, Func<JsonProperty, string> write)
    {
        string inside = string.Join(",\n", members.EnumerateObject().Select(member => $"{indent}{Step}{JsonValues.Text(member.Name)}: {write(member)}"));
        return inside.Length == 0 ? "{}" : $"{{\n{inside}\n{indent}}}";
    }

    private static int Count(IReadOnlyList<SceneEntity> entities) => entities.Sum(entity => 1 + Count(entity.Children));
}
