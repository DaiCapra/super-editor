using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>What a command is handed when it's run.</summary>
/// <param name="Arguments">What was written after its name.</param>
/// <param name="Scenes">The project's scenes, for finding the file a scene is in.</param>
/// <param name="Project">The project's folder, which files are named from.</param>
/// <param name="Records">The project's records. Whoever runs many commands passes the same one, which knows the files it has read.</param>
/// <param name="Values">What it reads and changes values in files through. A command never writes a file itself.</param>
/// <param name="History">What was done before, for undo and redo.</param>
/// <param name="Game">What builds the project's game and has it look at its content, or null where nothing can.</param>
/// <param name="Running">The project's game while it plays, or null where none can.</param>
/// <param name="View">What the editor's window shows, or null where there's no window.</param>
public sealed record CommandCall(
    CommandArguments Arguments,
    SceneFolder Scenes,
    ProjectFolder Project,
    RecordFolder Records,
    RecordedValues Values,
    CommandHistory History,
    IGameRuns? Game,
    IRunningGame? Running,
    IEditorView? View);
