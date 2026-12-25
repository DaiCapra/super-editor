namespace SuperEditor.Commands;

/// <summary>Every command the editor has. What lists or runs commands gets them from here.</summary>
public static class CommandList
{
    public static IReadOnlyList<IEditorCommand> All { get; } =
    [
        new SceneSetCommand(),
        new SceneUnsetCommand(),
        new SceneAddCommand(),
        new ScenePlaceCommand(),
        new SceneCopyCommand(),
        new SceneMoveCommand(),
        new SceneRenameCommand(),
        new SceneRemoveCommand(),
        new SceneDescribeCommand(),
        new RecordSetCommand(),
        new RecordUnsetCommand(),
        new RecordAddCommand(),
        new RecordCopyCommand(),
        new RecordRenameCommand(),
        new RecordRemoveCommand(),
        new CheckCommand(),
        new SchemasRefreshCommand(),
        new UndoCommand(),
        new RedoCommand(),
    ];
}
