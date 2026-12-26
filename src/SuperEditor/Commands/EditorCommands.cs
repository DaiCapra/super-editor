using SuperEditor.Files;
using SuperEditor.Logging;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>
/// The commands of the editor, run on the project a <see cref="SceneSession"/> has open. Each runs alone: it holds the
/// project's lock, reads the history from disk and changes values in memory, and only when it's done are the files
/// written and the history added to. So a running editor and a run with no window share one history.
/// </summary>
/// <param name="log">Where each command and its answer is noted, or null for nowhere.</param>
/// <param name="author">Who the commands are run for, a person or an agent. Without one, it's whoever is signed in.</param>
/// <param name="game">What builds the project's game and has it look at its content, or null where nothing can.</param>
/// <param name="commands">The commands that can be run. Without them, it's <see cref="CommandList.All"/>.</param>
/// <param name="records">
/// The records of the session's project as whoever shows them has read them, so that the first command doesn't read them
/// all again. Without them, the commands read them for themselves.
/// </param>
/// <param name="running">The project's game while it plays, or null where none can.</param>
public sealed class EditorCommands(
    SceneSession session,
    EditorLog? log = null,
    string? author = null,
    IGameRuns? game = null,
    IReadOnlyList<EditorCommand>? commands = null,
    RecordFolder? records = null,
    IRunningGame? running = null)
    : ICommandRunner
{
    private readonly string _author = author ?? Environment.UserName;
    private readonly IReadOnlyList<EditorCommand> _commands = commands ?? CommandList.All;

    /// <summary>The project's records, which are kept so that the next command knows the files that were read.</summary>
    private RecordFolder? _records = records;

    public CommandResult? Last { get; private set; }

    public int Revision { get; private set; }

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

    private CommandResult Run(EditorCommand command, CommandArguments arguments, string line)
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
            _records ??= new RecordFolder(project);
            var result = command.Run(new CommandCall(arguments, scenes, project, _records, values, history, game, running));
            if (!result.Ok || values.Changes.Count == 0)
            {
                return result;
            }

            if (command.Effect is CommandEffect.None or CommandEffect.Game)
            {
                throw new CommandRefused($"{command.Name} is listed as changing nothing, so what it changed wasn't written.");
            }

            values.Write(() => journal.Add(entries, history.NextEntry(line, values.Changes, result.Moved)));
            foreach (string file in values.Changes.SelectMany(change => new[] { change.File, change.MovedTo }).OfType<string>())
            {
                _records.Forget(file);
            }

            if (values.Changes.Any(change => change.MovedTo is not null))
            {
                session.RefreshNames();
            }

            if (OpenNow(scenes, project, values.Changes) is { } scene)
            {
                Follow(scene);
            }
            else
            {
                session.Reload(result.Moved);
            }

            return result;
        }
    }

    /// <summary>What the open scene is called now that its file was moved, or null when it wasn't.</summary>
    private string? OpenNow(SceneFolder scenes, ProjectFolder project, IReadOnlyList<ValueChange> changes) =>
        session.Name is { } open && changes.LastOrDefault(change => change.File == project.NameOf(scenes.FileOf(open)))?.MovedTo is { } to
            ? scenes.NameOf(project.FileOf(to))
            : null;

    /// <summary>
    /// Opens the scene that was open under its new name. What's selected and folded stays so, and the camera where it is, as
    /// nothing in the scene has changed.
    /// </summary>
    private void Follow(string scene)
    {
        string[] selected = [.. session.Selection.OrderBy(path => path == session.Selected)];
        var folded = Entities().Where(session.IsCollapsed).ToHashSet(StringComparer.Ordinal);
        var camera = session.Camera;
        var (pivot, yaw, pitch, distance) = (camera.Pivot, camera.Yaw, camera.Pitch, camera.Distance);

        session.Open(scene);
        session.SelectSeveral(selected);
        foreach (string path in Entities().Where(path => session.IsCollapsed(path) != folded.Contains(path)))
        {
            session.Toggle(path);
        }

        (camera.Pivot, camera.Yaw, camera.Pitch, camera.Distance) = (pivot, yaw, pitch, distance);

        string[] Entities() => [.. (session.Whole?.Scene ?? session.Scene)?.All.Select(entity => entity.Path) ?? []];
    }

    /// <summary>The command a line starts with the name of, and what comes after the name.</summary>
    private (EditorCommand Command, CommandArguments Arguments) Find(string line)
    {
        if (line.Length == 0)
        {
            throw new CommandRefused($"There's no command here. The commands are {Names(_commands)}.");
        }

        if (CommandLookup.Named(_commands, line) is var (command, after))
        {
            return (command, new CommandArguments(command, after));
        }

        string[] words = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        string first = words[0];
        var near = _commands.Where(command => command.Name.StartsWith(first + " ", StringComparison.Ordinal)).ToList();
        throw new CommandRefused(near.Count > 0
            ? $"There's no command {string.Join(' ', words.Take(2))}. The ones that start with {first} are {Names(near)}."
            : $"There's no command {first}. The commands are {Names(_commands)}.");
    }

    private static string Names(IReadOnlyList<EditorCommand> commands) => string.Join(", ", commands.Select(command => command.Name));
}
