using SuperEditor.Commands;

namespace SuperEditor.Palette;

/// <summary>
/// What the command palette has open. The editor keeps it, so its keys can open and close the palette as well as the
/// palette itself.
/// </summary>
/// <param name="commands">The commands it lists. Without any given, every command the editor has.</param>
public sealed class CommandPaletteState(IReadOnlyList<EditorCommand>? commands = null) : Openable
{
    private readonly IReadOnlyList<EditorCommand> _commands = commands ?? CommandList.All;

    /// <summary>What finds the project's files and records, or null for commands alone. Set in an open palette, it searches again with it.</summary>
    public QuickOpen? Things
    {
        get;
        set
        {
            field = value;
            if (Open)
            {
                value?.Look();
                Fill(Query);
            }
        }
    }

    /// <summary>Whether there's a project whose files it finds along with the commands.</summary>
    public bool FindsFiles => Things is { HasProject: true };

    /// <summary>What's in the box.</summary>
    public string Query { get; private set; } = "";

    /// <summary>
    /// The commands and the files that fit what's in the box, the best first, or every command for an empty box. While a
    /// command is being written it's that one alone.
    /// </summary>
    public IReadOnlyList<PaletteMatch> Matches { get; private set; } = CommandSearch.Find(commands ?? CommandList.All, "");

    /// <summary>
    /// The command whose arguments are being written: the box has its whole name and at least a space after that. Enter
    /// then runs the box as it is. It's null while a command is still being looked for.
    /// </summary>
    public EditorCommand? Written { get; private set; }

    /// <summary>Which of <see cref="Matches"/> Enter picks, counted from 0. It's 0 when there are none.</summary>
    public int Highlighted { get; private set; }

    /// <summary>Why the command that was run last couldn't do what it's asked, until the box changes. Null when nothing was refused.</summary>
    public string? Refusal { get; private set; }

    /// <summary>Rises each time <see cref="Step"/> moves the highlight, so the list can scroll to it again.</summary>
    public int Steps { get; private set; }

    /// <summary>Rises each time the box should take the keyboard again, such as after a click on a row took it away.</summary>
    public int Focuses { get; private set; }

    /// <summary>
    /// Opens the palette with this in the box, or an empty one, and the best match highlighted. The files are looked up
    /// from here on and not for every letter that's typed.
    /// </summary>
    public override void Show(string? query = null)
    {
        Open = true;
        Things?.Look();
        Fill(query ?? "");
        Focuses++;
    }

    /// <summary>Takes what was typed in the box.</summary>
    public void Search(string query)
    {
        // Enter sends the text that's already here, and that must not move the highlight back to the first match.
        if (query != Query)
        {
            Fill(query);
        }
    }

    /// <summary>Moves the highlight by this many rows, round from the last to the first and back.</summary>
    public void Step(int by)
    {
        int count = Matches.Count;
        if (count == 0)
        {
            return;
        }

        Highlighted = (Highlighted + by % count + count) % count;
        Steps++;
    }

    /// <summary>Does what Enter does with <paramref name="typed"/> in the box: picks what's highlighted, or runs the line being written.</summary>
    public void Enter(string typed, ICommandRunner runner)
    {
        if (!Open)
        {
            return;
        }

        Search(typed);
        if (Written is not null)
        {
            Run(Query, runner);
        }
        else if (Matches.Count > 0)
        {
            Pick(Matches[Highlighted], runner);
        }
    }

    /// <summary>Picks something from the list: opens a file, or does what <see cref="Pick(EditorCommand, ICommandRunner)"/> does with a command.</summary>
    public void Pick(PaletteMatch match, ICommandRunner runner)
    {
        if (match is CommandMatch { Command: var command })
        {
            Pick(command, runner);
        }
        else if (Open && match is FileMatch file)
        {
            Close();
            Things?.Open(file);
        }
    }

    /// <summary>
    /// Picks a command from the list. One that takes nothing after its name is run. Any other is put in the box with a
    /// space after it, for its arguments to be written.
    /// </summary>
    public void Pick(EditorCommand command, ICommandRunner runner)
    {
        if (!Open)
        {
            return;
        }

        if (command.Arguments.Length == 0)
        {
            Run(command.Name, runner);
            return;
        }

        Search(command.Name + " ");
        Focuses++;
    }

    private void Run(string line, ICommandRunner runner)
    {
        var result = runner.Run(line.Trim());
        if (result.Ok)
        {
            Close();
            return;
        }

        Refusal = result.Text;
        Focuses++;
    }

    private void Fill(string query)
    {
        Query = query;
        Refusal = null;
        Written = WrittenIn(query);
        Matches = Written is { } written ? [new CommandMatch(written)] : CommandSearch.Find(_commands, query, Things);
        Highlighted = 0;
    }

    /// <summary>The command whose name is done in this text, which it is once there's a space after it.</summary>
    private EditorCommand? WrittenIn(string query) =>
        CommandLookup.Named(_commands, query) is var (command, after) && (after.Length > 0 || char.IsWhiteSpace(query[^1]))
            ? command
            : null;
}
