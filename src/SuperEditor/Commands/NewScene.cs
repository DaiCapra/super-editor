using SuperEditor.Browser;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>Checks the name of a scene that isn't there yet, and starts its file as people write one.</summary>
internal static class NewScene
{
    /// <summary>What each line is indented by for every object it's in.</summary>
    public const string Step = "  ";

    /// <summary>What the engine writes for the scenes of a project, from the content folder.</summary>
    private const string SchemaFile = ".schemas/scenes.schema.json";

    /// <summary>Refuses a name that no scene can have, or that one has, and gives the file it goes in.</summary>
    public static string FileOf(CommandCall call, string scene)
    {
        string word = SceneNames.WordFor(scene);
        if (!SceneNames.Plain(scene).Split(ScenePath.Separator).All(NewRecord.CanBeFile))
        {
            throw new CommandRefused($"{CommandArguments.Written(scene)} can't be a {word}'s name, as its file is called that too. Use letters, numbers and dashes, such as before-the-crash.");
        }

        string file = SceneTree.FileOf(call, scene);
        return call.Values.Text(file) is null ? file : throw new CommandRefused($"There's a {word} {scene} already, in {file}. Pick another name.");
    }

    /// <summary>The whole file of a scene. In a project it says which schema a text editor uses for it.</summary>
    /// <param name="entities">The object of its entities, with its lines after the first indented for where it goes.</param>
    public static string Text(CommandCall call, string scene, string entities)
    {
        string schema = call.Scenes.Project is null
            ? ""
            : $"{Step}\"$schema\": {JsonValues.Text(RelativePaths.From(ContentFolder.Above(ContentFiles.PathOf(scene)), SchemaFile))},\n";
        return $"{{\n{schema}{Step}\"{SceneReader.EntitiesKey}\": {entities}\n}}\n";
    }
}
