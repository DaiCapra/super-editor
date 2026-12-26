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
/// <param name="view">What the editor's window shows, or null where there's no window.</param>
public sealed class EditorCommands(
    SceneSession session,
    EditorLog? log = null,
    string? author = null,
    IGameRuns? game = null,
    IReadOnlyList<EditorCommand>? commands = null,
    RecordFolder? records = null,
    IRunningGame? running = null,
    IEditorView? view = null)
    : ICommandRunner
{
    private readonly string _author = author ?? Environment.UserName;
    private readonly IReadOnlyList<EditorCommand> _commands = commands ?? CommandList.All;

    /// <summary>The project's records, which are kept so that the next command knows the files that were read.</summary>
    private RecordFolder? _records = records;

    /// <summary>The number the history has for the command that was run last, or null when that changed nothing.</summary>
    private int? _number;

    /// <summary>How many lines of the log are of the command that was run last, and what the log's revision was after them.</summary>
    private (int Lines, int Revision) _logged;

    public CommandResult? Last { get; private set; }

    public int Revision { get; private set; }

    public bool IsNewest
    {
        get
        {
            if (_number is not { } number || session.Folder is not { } scenes)
            {
                return false;
            }

            try
            {
                var journal = new CommandJournal(new StateFolder(ProjectFolder.Of(scenes)).JournalFile);
                return journal.Read().LastOrDefault(entry => entry.Author == _author)?.Number == number;
            }
            catch (Exception exception) when (TextFiles.IsFailure(exception))
            {
                return false;
            }
        }
    }

    public CommandResult Run(string command)
    {
        _number = null;
        return Noted(command, null);
    }

    public CommandResult Instead(string? command)
    {
        if (command is null && _number is null)
        {
            return new CommandResult(true, "There's nothing to take back.");
        }

        // The log has what was typed in the end, and not each letter on the way there.
        if (log is not null && log.Revision == _logged.Revision && Last is { Ok: true })
        {
            log.TakeBack(_logged.Lines);
        }

        int? replaced = _number;
        _number = null;
        return Noted(command, replaced);
    }

    /// <param name="command">The command, or null to only take one back.</param>
    /// <param name="replaced">The number of the command that this one comes in the place of, or null.</param>
    private CommandResult Noted(string? command, int? replaced)
    {
        int before = log is null ? 0 : log.Gone + log.Lines.Count;
        // A line break means no more than a space in a command, also inside its JSON.
        string? line = command?.Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (line is not null)
        {
            log?.Add(LogKind.Command, line);
        }

        var result = Answer(line, replaced);
        if (line is not null || !result.Ok)
        {
            log?.AddLines(LogKind.Command, result.Text, problem: !result.Ok);
        }

        // One that was refused in another's place has left that one as it was, which can still be taken back.
        _number ??= result.Ok ? null : replaced;
        _logged = log is null ? default : (log.Gone + log.Lines.Count - before, log.Revision);
        Last = result;
        Revision++;
        return result;
    }

    private CommandResult Answer(string? line, int? replaced)
    {
        try
        {
            if (line is null)
            {
                return TakeBack(replaced!.Value);
            }

            var (command, arguments) = Find(line);
            return Run(command, arguments, line, replaced);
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

    private SceneFolder Scenes() =>
        session.Folder ?? throw new CommandRefused("No project is open. Start the editor with a project's folder to run commands on it.");

    /// <summary>Takes the last command back and out of the history.</summary>
    private CommandResult TakeBack(int number)
    {
        var project = ProjectFolder.Of(Scenes());
        var state = new StateFolder(project);
        using (state.Lock())
        {
            var journal = new CommandJournal(state.JournalFile);
            var entries = journal.Read();
            if (WithoutLast(project, entries, number) is not var (values, files))
            {
                throw new CommandRefused("What was typed can't be taken back, as something else has changed since.");
            }

            values.Write(() => journal.Replace(entries, null));
            _number = null;
            Forget(files);
            session.RefreshNames();
            session.Reload();
            return new CommandResult(true, "Taken back.");
        }
    }

    /// <summary>
    /// The project's values as they were before the last command, and the files that takes, or null when that command isn't
    /// the last any more or what it changed was changed again.
    /// </summary>
    private (RecordedValues Values, string[] Files)? WithoutLast(ProjectFolder project, IReadOnlyList<JournalEntry> entries, int? number)
    {
        if (number is null || entries.Count == 0 || entries[^1] is not { Undoes: null, Redoes: null, Moved: null } last
            || last.Number != number || last.Author != _author || last.Changes?.Any(change => change.MovedTo is not null) != false)
        {
            return null;
        }

        var values = new RecordedValues(project);
        try
        {
            new CommandHistory(entries, _author, values).TakeBackLast();
        }
        catch (CommandRefused)
        {
            return null;
        }

        values.ForgetChanges();
        return (values, [.. last.Changes.Select(change => change.File)]);
    }

    private void Forget(IEnumerable<string> files)
    {
        foreach (string file in files)
        {
            _records?.Forget(file);
        }
    }

    /// <param name="replaced">The number of the command that this one comes in the place of, or null.</param>
    private CommandResult Run(EditorCommand command, CommandArguments arguments, string line, int? replaced)
    {
        var scenes = Scenes();
        var project = ProjectFolder.Of(scenes);
        var state = new StateFolder(project);

        // These have nothing to do with the history, and the first can take minutes.
        bool apart = command.Effect is CommandEffect.Game or CommandEffect.View;
        using (apart ? null : state.Lock())
        {
            var journal = new CommandJournal(state.JournalFile);
            var entries = apart ? [] : journal.Read();
            var without = command.Effect == CommandEffect.Edit ? WithoutLast(project, entries, replaced) : null;
            var values = without?.Values ?? new RecordedValues(project);
            var history = new CommandHistory(without is null ? entries : [.. entries.SkipLast(1)], _author, values);
            _records ??= new RecordFolder(project);
            var result = command.Run(new CommandCall(arguments, scenes, project, _records, values, history, game, running, view));
            if (!result.Ok || (values.Changes.Count == 0 && without is null))
            {
                return result;
            }

            if (command.Effect is CommandEffect.None or CommandEffect.Game or CommandEffect.View)
            {
                throw new CommandRefused($"{command.Name} is listed as changing nothing, so what it changed wasn't written.");
            }

            // One that comes in another's place and leaves everything as it was before that has no place in the history.
            var entry = values.Changes.Count == 0 ? null : history.NextEntry(line, values.Changes, result.Moved);
            values.Write(() =>
            {
                if (without is null)
                {
                    journal.Add(entries, entry!);
                }
                else
                {
                    journal.Replace(entries, entry);
                }
            });
            _number = entry?.Number;
            Forget(values.Changes.SelectMany(change => new[] { change.File, change.MovedTo }).OfType<string>().Concat(without?.Files ?? []));

            if (values.Changes.Any(change => change.MovedTo is not null || ComesOrGoes(change)))
            {
                session.RefreshNames();
            }

            if (OpenNow(scenes, project, values.Changes) is { } scene)
            {
                Follow(scene);
            }
            else if (LeftFor(scenes, project, values.Changes) is { } other)
            {
                session.Open(other);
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

    /// <summary>Whether a change is a whole file that's there now and wasn't, or the other way round.</summary>
    private static bool ComesOrGoes(ValueChange change) => change.IsFile && (change.Before is null || change.After is null);

    /// <summary>
    /// The scene to go to when the open one's file is gone, as after the undo of what made it: another one that the same
    /// command changed. Null when the open one is still there, or there's no such other.
    /// </summary>
    private string? LeftFor(SceneFolder scenes, ProjectFolder project, IReadOnlyList<ValueChange> changes) =>
        session.Name is { } open && changes.LastOrDefault(change => change.File == project.NameOf(scenes.FileOf(open))) is { After: null } gone && ComesOrGoes(gone)
            ? session.Names.FirstOrDefault(name => changes.Any(change => change.File == project.NameOf(scenes.FileOf(name))))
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
