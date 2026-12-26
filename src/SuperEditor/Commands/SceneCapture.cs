using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>Saves the running game's entities as a scene file, for <c>scene capture</c>.</summary>
internal static class SceneCapture
{
    /// <summary>What the engine writes for the scenes of a project, from the folder those are in.</summary>
    private const string SchemaFile = ".schemas/scenes.schema.json";

    private const string Step = "  ";

    /// <summary>Makes a scene out of the running game's entities. The game is asked last, once there's a place to put them.</summary>
    public static CommandResult Run(CommandCall call)
    {
        string scene = call.Arguments.Next();
        call.Arguments.End();
        if (!scene.Split(ScenePath.Separator).All(NewRecord.CanBeFile))
        {
            throw new CommandRefused($"{CommandArguments.Written(scene)} can't be a scene's name, as its file is called that too. Use letters, numbers and dashes, such as before-the-crash.");
        }

        string file = call.Project.NameOf(call.Scenes.FileOf(scene));
        if (call.Values.Text(file) is not null)
        {
            throw new CommandRefused($"There's a scene {scene} already, in {file}. Pick another name.");
        }

        var game = call.Running ?? throw new CommandRefused("No game is running here. Play it in the editor, and run this there.");
        var captured = game.Capture();
        if (SceneReader.Read(captured.Scene).Scene is not { } read || !JsonFiles.Parse(captured.Scene).TryGetProperty(SceneReader.EntitiesKey, out var entities))
        {
            throw new CommandRefused("The game answered with something that isn't a scene.");
        }

        string schema = call.Scenes.Project is null
            ? ""
            : $"{Step}\"$schema\": {JsonValues.Text(string.Concat(Enumerable.Repeat("../", scene.Split(ScenePath.Separator).Length)) + SchemaFile)},\n";
        call.Values.SetText(file, $"{{\n{schema}{Step}\"{SceneReader.EntitiesKey}\": {Entities(entities, Step)}\n}}\n");

        int count = Count(read.Entities);
        string[] leftOut = [.. captured.LeftOut.Select(left => $"{left.What} of {(left.Entities == 1 ? "one entity" : $"{left.Entities} entities")}: it {left.Why.TrimEnd('.')}.")];
        return new CommandResult(true, $"{scene} has {(count == 1 ? "the one entity" : $"the {count} entities")} of the running game, in {file}."
            + (leftOut.Length == 0 ? "" : $"\nIt doesn't have these, as no scene file can:\n{string.Join('\n', leftOut)}"));
    }

    /// <summary>Entities by name, each over several lines as people write them in a scene file.</summary>
    /// <param name="indent">What the line that this starts on is indented by.</param>
    private static string Entities(JsonElement entities, string indent) =>
        Lines(entities, indent, entity => Lines(entity.Value, indent + Step, part =>
            part.Name == SceneReader.ChildrenKey ? Entities(part.Value, indent + Step + Step) : JsonValues.Spaced(part.Value)));

    private static string Lines(JsonElement members, string indent, Func<JsonProperty, string> write)
    {
        string inside = string.Join(",\n", members.EnumerateObject().Select(member => $"{indent}{Step}{JsonValues.Text(member.Name)}: {write(member)}"));
        return inside.Length == 0 ? "{}" : $"{{\n{inside}\n{indent}}}";
    }

    private static int Count(IReadOnlyList<SceneEntity> entities) => entities.Sum(entity => 1 + Count(entity.Children));
}
