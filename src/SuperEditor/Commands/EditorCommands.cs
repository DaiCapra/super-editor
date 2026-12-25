using SuperEditor.Files;
using SuperEditor.Logging;
using SuperEditor.Records;

namespace SuperEditor.Commands;

/// <summary>
/// The commands of the editor, run on the project a <see cref="SceneSession"/> has open. Each runs alone: it holds the
/// project's lock, reads the history from disk and changes values in memory, and only when it's done are the files
/// written and the history added to. So a running editor and a run with no window share one history.
/// </summary>
/// <param name="commands">The commands that can be run, such as <see cref="CommandList.All"/>.</param>
/// <param name="log">Where each command and its answer is noted, or null for nowhere.</param>
/// <param name="author">Who the commands are run for, a person or an agent. Without one, it's whoever is signed in.</param>
/// <param name="game">What builds the project's game and has it look at its content, or null where nothing can.</param>
public sealed class EditorCommands(SceneSession session, IReadOnlyList<IEditorCommand> commands, EditorLog? log = null, string? author = null, IGameRuns? game = null)
    : ICommandRunner
{
    /// <summary>The records of the project the last command ran on.</summary>
    private (string Root, RecordFolder Folder)? _records;

    private readonly string _author = author ?? Environment.UserName;

    public CommandResult? Last { get; private set; }

    public int Revision { get; private set; }

    /// <summary>The commands for the project a session has open, which say what they did in a log when given one.</summary>
    /// <param name="author">Who the commands are run for, a person or an agent. Without one, it's whoever is signed in.</param>
    /// <param name="game">What builds the project's game and has it look at its content, or null where nothing can.</param>
    public static EditorCommands For(SceneSession session, EditorLog? log = null, string? author = null, IGameRuns? game = null) =>
        new(session, CommandList.All, log, author, game);

    public CommandResult Run(string command)
    {
        // A line break means no more than a space in a command, also inside its JSON.
        string line = command.Replace('\r', ' ').Replace('\n', ' ').Trim();
        log?.Add(LogKind.Command, line);
        var result = Answer(line);
        log?.AddLines(LogKind.Command, result.Text, problem: !result.Ok);
        Last = result;
        Revision++;
        return result;
    }

    private CommandResult Answer(string line)
    {
        try
        {
            var (command, arguments) = Find(line);
            return Run(command, arguments, line);
        }
        catch (CommandRefused refused)
        {
            return new CommandResult(false, refused.Message);
        }
        catch (Exception exception) when (TextFiles.IsFailure(exception))
        {
            return new CommandResult(false, $"The project's files couldn't be read or written: {exception.Message}");
        }
    }

    private CommandResult Run(IEditorCommand command, CommandArguments arguments, string line)
    {
        if (session.Folder is not { } scenes)
        {
            throw new CommandRefused("No project is open. Start the editor with a project's folder to run commands on it.");
        }

        var project = ProjectFolder.Of(scenes);
        var state = new StateFolder(project);
        bool runsGame = command.Effect == CommandEffect.Game;
        using (runsGame ? null : state.Lock())
        {
            var journal = new CommandJournal(state.JournalFile);
            var entries = runsGame ? [] : journal.Read();
            var values = new RecordedValues(project);
            var history = new CommandHistory(entries, _author, values);
            if (_records?.Root != project.Root)
            {
                _records = (project.Root, new RecordFolder(project));
            }

            var records = _records.Value.Folder;
            var result = command.Run(new CommandCall(arguments, scenes, project, records, values, history, game));
            if (!result.Ok || values.Changes.Count == 0)
            {
                return result;
            }

            if (command.Effect is CommandEffect.None or CommandEffect.Game)
            {
                throw new CommandRefused($"{command.Name} is listed as changing nothing, so what it changed wasn't written.");
            }

            values.Write(() => journal.Add(entries, history.NextEntry(line, values.Changes, result.Moved)));
            foreach (var change in values.Changes)
            {
                records.Forget(change.File);
            }

            session.Reload(result.Moved);
            return result;
        }
    }

    /// <summary>The command a line starts with the name of, and what comes after the name.</summary>
    private (IEditorCommand Command, CommandArguments Arguments) Find(string line)
    {
        if (line.Length == 0)
        {
            throw new CommandRefused($"There's no command here. The commands are {Names(commands)}.");
        }

        if (CommandLookup.Named(commands, line) is var (command, after))
        {
            return (command, new CommandArguments(command, after));
        }

        string[] words = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        string first = words[0];
        var near = commands.Where(command => command.Name.StartsWith(first + " ", StringComparison.Ordinal)).ToList();
        throw new CommandRefused(near.Count > 0
            ? $"There's no command {string.Join(' ', words.Take(2))}. The ones that start with {first} are {Names(near)}."
            : $"There's no command {first}. The commands are {Names(commands)}.");
    }

    private static string Names(IReadOnlyList<IEditorCommand> commands) => string.Join(", ", commands.Select(command => command.Name));
}
