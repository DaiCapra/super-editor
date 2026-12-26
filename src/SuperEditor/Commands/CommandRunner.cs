using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>What a command answered: whether it did what it was asked, and what it has to say about it, as plain text.</summary>
public sealed record CommandResult(bool Ok, string Text)
{
    /// <summary>The entity that has another path now, so that whatever knew it by its path can go on knowing it. Null when none has.</summary>
    public EntityMove? Moved { get; init; }
}

/// <summary>
/// Runs the editor's commands. A command is one line of text that names what it acts on, such as
/// <c>scene set crypt door/handle transform.position [1, 0, 2]</c>, so the same line does the same thing whoever sends
/// it: a panel, a key, or an agent with no window. Nothing in the editor changes a project's files any other way. See
/// plans/commands.md.
/// </summary>
public interface ICommandRunner
{
    /// <summary>The answer to the command that was run last, or null before any was.</summary>
    CommandResult? Last { get; }

    /// <summary>Rises each time a command has been run, whether it did anything or not.</summary>
    int Revision { get; }

    /// <summary>
    /// Whether the command that was run last here changed something, and is still the last in the history of whoever it was
    /// run for, so that an undo is of that one. A run with no window can have put another after it.
    /// </summary>
    bool IsNewest => true;

    /// <summary>
    /// Runs a command and gives its answer. A command that isn't known, or can't do what it's asked, answers with
    /// <see cref="CommandResult.Ok"/> false and why: it doesn't throw.
    /// </summary>
    CommandResult Run(string command);

    /// <summary>
    /// Runs a command in place of the one that was run last, such as for each letter of a number that's being typed, so
    /// that one undo takes all of them back. For null, the last one is only taken back. When that can't be, as something
    /// else has changed the value since, the command is run as any other.
    /// </summary>
    CommandResult Instead(string? command);
}
