using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>Answers with a scene as text, for an agent to look at what it built.</summary>
public sealed class SceneDescribeCommand : IEditorCommand
{
    public string Name => "scene describe";

    public string Arguments => "<scene>";

    public string Summary => "Prints a scene's tree with its components, and what's wrong with its files.";

    public string Example => "scene describe crypt";

    public CommandEffect Effect => CommandEffect.None;

    public CommandResult Run(CommandCall call)
    {
        string scene = SceneTree.Next(call).Name;
        call.Arguments.End();
        var files = new SceneFiles(call.Scenes, scene, null);
        return new CommandResult(true, string.Join('\n', SceneDescription.Of(scene, files.Scene, files.Problems)));
    }
}
