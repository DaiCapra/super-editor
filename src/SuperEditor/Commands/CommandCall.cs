using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>What a command is handed when it's run.</summary>
/// <param name="Arguments">What was written after its name.</param>
/// <param name="Scenes">The project's scenes, for finding the file a scene is in.</param>
/// <param name="Project">The project's folder, which files are named from.</param>
/// <param name="Values">What it reads and changes values in files through. A command never writes a file itself.</param>
/// <param name="History">What was done before, for undo and redo.</param>
public sealed record CommandCall(
    CommandArguments Arguments,
    SceneFolder Scenes,
    ProjectFolder Project,
    IProjectValues Values,
    CommandHistory History)
{
    /// <summary>The project's records. Whoever runs many commands passes the same one, which knows the files it has read.</summary>
    public RecordFolder Records { get; init; } = new(Project);
}
