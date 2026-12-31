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

    /// <summary>It changes what the window of an open editor shows and no file, so it stays out of the history.</summary>
    View,

    /// <summary>It goes back or forward through the history, as undo and redo do.</summary>
    History,
}

/// <summary>
/// One of the editor's commands. A new one is a row in <see cref="CommandList"/>. It names what it acts on in its
/// arguments, and never means "the selected one". The same command on the same files has to give the same bytes on every
/// machine, so nothing from a clock, a random number or a machine's paths goes into what it writes. Only
/// <c>scene capture</c> and <c>scene bring</c> can't promise that, as they're for keeping what the running game has at that moment.
/// </summary>
/// <param name="Name">What it's run by: one or two words, such as <c>scene set</c>.</param>
/// <param name="Arguments">What comes after the name, such as <c>&lt;scene&gt; &lt;entity&gt;</c>. Empty when nothing does.</param>
/// <param name="Summary">What it does, in one sentence.</param>
/// <param name="Example">A whole command that can be run on the sample project <c>samples/crypt</c>. A test runs it there.</param>
/// <param name="Run">
/// Does it and answers in one line, or in several when it's asked to print something. It throws <see cref="CommandRefused"/>
/// when it can't do what it's asked, and then nothing it changed on the way is written.
/// </param>
public record EditorCommand(
    string Name, string Arguments, string Summary, string Example, Func<CommandCall, CommandResult> Run, CommandEffect Effect = CommandEffect.Edit)
{
    /// <summary>
    /// The command that has to be run on the sample project before the example can be, when the sample has nothing in it to
    /// do that with. Null for most.
    /// </summary>
    public string? First { get; init; }

    /// <summary>The name and the arguments, as someone would write them.</summary>
    public string Usage => Arguments.Length == 0 ? Name : $"{Name} {Arguments}";
}
