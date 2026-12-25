namespace SuperEditor.Commands;

/// <summary>What running a command does to the project's files.</summary>
public enum CommandEffect
{
    /// <summary>It changes nothing, so it stays out of the history.</summary>
    None,

    /// <summary>It changes files. That goes into the history, and undo takes it back.</summary>
    Edit,

    /// <summary>
    /// It builds and runs the project's game and changes none of the editor's values. That can take minutes, so it
    /// doesn't keep other commands waiting, and it stays out of the history.
    /// </summary>
    Game,

    /// <summary>It goes back or forward through the history, as undo and redo do.</summary>
    History,
}

/// <summary>
/// One of the editor's commands. A new command is an <see cref="EditorCommand"/> added to <see cref="CommandList"/>.
/// It names what it acts on in its arguments, and never means "the selected one". The same command on the same files
/// has to give the same bytes on every machine, so nothing from a clock, a random number or a machine's paths goes into
/// what it writes.
/// </summary>
public interface IEditorCommand
{
    /// <summary>What it's run by: one or two words, such as <c>scene set</c>.</summary>
    string Name { get; }

    /// <summary>What comes after the name, such as <c>&lt;scene&gt; &lt;entity&gt;</c>. Empty when nothing does.</summary>
    string Arguments { get; }

    /// <summary>What it does, in one sentence.</summary>
    string Summary { get; }

    /// <summary>A whole command that can be run on the sample project <c>samples/crypt</c>. A test runs it there.</summary>
    string Example { get; }

    CommandEffect Effect { get; }

    /// <summary>The name and the arguments, as someone would write them.</summary>
    string Usage => Arguments.Length == 0 ? Name : $"{Name} {Arguments}";

    /// <summary>
    /// Does it and answers in one line, or in several when it's asked to print something. It throws <see cref="CommandRefused"/> when it can't do what it's asked, and
    /// then nothing it changed on the way is written.
    /// </summary>
    CommandResult Run(CommandCall call);
}

/// <summary>A command with what's said of it, which leaves a class for each only what it does.</summary>
public abstract class EditorCommand(string name, string arguments, string summary, string example, CommandEffect effect = CommandEffect.Edit)
    : IEditorCommand
{
    public string Name => name;

    public string Arguments => arguments;

    public string Summary => summary;

    public string Example => example;

    public CommandEffect Effect => effect;

    public abstract CommandResult Run(CommandCall call);
}
