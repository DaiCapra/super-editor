using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>
/// Goes back and forward through what one author has done. It works from the changes in the journal alone, so it does
/// for every command there is. It looks at the values and not the files: each has to be what the history left there
/// before any is changed, so an edit made since is never overwritten.
/// </summary>
/// <param name="entries">The journal, oldest first.</param>
/// <param name="author">Whose commands are taken back and done again.</param>
/// <param name="values">What the files are looked at and changed through.</param>
public sealed class CommandHistory(IReadOnlyList<JournalEntry> entries, string author, RecordedValues values)
{
    /// <summary>The number of the command that was taken back, or else done again. Null before either.</summary>
    private (int Number, bool Undo)? _went;

    /// <summary>Takes back the author's last command that still stands, and gives what the journal has of it.</summary>
    public JournalEntry Undo() =>
        Go(Mine().Standing.LastOrDefault() ?? throw new CommandRefused($"There's no command by {author} to undo."), undo: true);

    /// <summary>Does the command the author last undid again, and gives what the journal has of it.</summary>
    public JournalEntry Redo() =>
        Go(Mine().Undone.LastOrDefault() ?? throw new CommandRefused($"There's no undone command by {author} to do again."), undo: false);

    /// <summary>What the journal is to say of the command that was just run.</summary>
    /// <param name="changes">What it changed. After an undo or a redo the entry leaves it out: the command it was of has it.</param>
    /// <param name="moved">The entity it gave another path, which an entry of those leaves out too.</param>
    public JournalEntry NextEntry(string command, IReadOnlyList<ValueChange> changes, EntityMove? moved)
    {
        var entry = new JournalEntry(entries.Count == 0 ? 1 : entries[^1].Number + 1, author, command);
        return _went switch
        {
            null => entry with { Changes = changes, Moved = moved },
            (var number, true) => entry with { Undoes = number },
            (var number, false) => entry with { Redoes = number },
        };
    }

    /// <summary>Takes everything a command changed back, the last first, or makes it again.</summary>
    private JournalEntry Go(JournalEntry command, bool undo)
    {
        foreach (var change in undo ? Changes(command).Reverse() : Changes(command))
        {
            Make(command, change, undo);
        }

        _went = (command.Number, undo);
        return command;
    }

    /// <summary>
    /// The author's commands that still stand and the ones they undid, the last to be undone last. A new command ends
    /// what could be done again.
    /// </summary>
    private (List<JournalEntry> Standing, List<JournalEntry> Undone) Mine()
    {
        var standing = new List<JournalEntry>();
        var undone = new List<JournalEntry>();
        foreach (var entry in entries.Where(entry => entry.Author == author))
        {
            if (entry.Undoes is { } taken)
            {
                Pass(taken, standing, undone);
            }
            else if (entry.Redoes is { } again)
            {
                Pass(again, undone, standing);
            }
            else
            {
                standing.Add(entry);
                undone.Clear();
            }
        }

        return (standing, undone);
    }

    private static void Pass(int number, List<JournalEntry> from, List<JournalEntry> to)
    {
        int at = from.FindLastIndex(entry => entry.Number == number);
        if (at >= 0)
        {
            to.Add(from[at]);
            from.RemoveAt(at);
        }
    }

    /// <summary>Takes a change of a command back, or makes it again. It's refused when what's there isn't what the history left.</summary>
    private void Make(JournalEntry command, ValueChange change, bool undo)
    {
        var (was, now) = undo ? (change.After, change.Before) : (change.Before, change.After);
        if (change.IsFile)
        {
            Check(command, change, undo, values.Text(change.File) == was);
            values.SetText(change.File, now);
            return;
        }

        if (change.Renamed is { } renamed)
        {
            var (from, to) = Ends(change, renamed, undo);
            Check(command, from, undo, values.Get(from.File, from.Path) is not null);
            Check(command, to, undo, values.Get(to.File, to.Path) is null);
            values.Rename(from.File, from.Path, to.Path[^1]);
            return;
        }

        Check(command, change, undo, JsonValues.Same(values.Get(change.File, change.Path), was) && HasPlace(change));
        if (undo && was is null)
        {
            values.PutBack(change);
        }
        else if (undo && now is null)
        {
            values.TakeOut(change);
        }
        else if (now is null)
        {
            values.Remove(change.File, change.Path, change.Above);
        }
        else
        {
            values.Set(change.File, change.Path, now, change.Order, change.Notes);
        }
    }

    /// <summary>Refuses to go on when what a change is of isn't as it should be.</summary>
    private void Check(JournalEntry command, ValueChange change, bool undo, bool asLeft)
    {
        if (!asLeft)
        {
            string who = ChangedBy(command, change) is { } later ? $"by {later.Author} with {later.Command}" : "outside the editor";
            throw new CommandRefused($"Can't {(undo ? "undo" : "redo")} {command.Command}: {RecordedValues.Name(change.File, change.Path)} was changed since, {who}.");
        }
    }

    /// <summary>What a rename takes a value from and to, which is the other way round when it's undone.</summary>
    private static (ValueChange From, ValueChange To) Ends(ValueChange change, string renamed, bool undo)
    {
        var other = change with { Path = [.. change.Path.SkipLast(1), renamed] };
        return undo ? (other, change) : (change, other);
    }

    /// <summary>
    /// Whether the object a value goes in is there. When it's gone, such as after its entity was renamed, setting the
    /// value would make a second one out of nothing.
    /// </summary>
    private bool HasPlace(ValueChange change) =>
        change.Path.Count == 1 || JsonValues.IsObject(values.Get(change.File, [.. change.Path.SkipLast(1)]));

    /// <summary>
    /// Whose command gave a value what it has now, since the command that's being undone or done again last touched it.
    /// Null when the journal has no command that did, so it was changed by hand or by another program.
    /// </summary>
    private JournalEntry? ChangedBy(JournalEntry command, ValueChange change)
    {
        // The author's own later commands have all been undone, or one of them would be the last.
        var since = entries.Reverse().TakeWhile(entry => entry != command && entry.Undoes != command.Number && entry.Redoes != command.Number);
        foreach (var entry in since.Where(entry => entry.Author != author))
        {
            var touching = Results(entry).Where(result => Touch(result.Change, change)).ToList();
            if (touching.Count > 0)
            {
                return touching.Any(result => IsNow(result.Change, result.Value)) ? entry : null;
            }
        }

        return null;
    }

    /// <summary>What an entry left in the files: what its command wrote, or for an undo what was there before that.</summary>
    private IEnumerable<(ValueChange Change, string? Value)> Results(JournalEntry entry)
    {
        bool undone = entry.Undoes is not null;
        var command = (entry.Undoes ?? entry.Redoes) is { } number ? entries.FirstOrDefault(other => other.Number == number) : entry;
        foreach (var change in Changes(command))
        {
            if (change.Renamed is { } renamed)
            {
                // A rename changed no value: nothing has the one name, and the other has whatever is there now.
                var (gone, there) = Ends(change, renamed, undone);
                yield return (gone, null);
                yield return (there, values.Get(there.File, there.Path));
            }
            else
            {
                yield return (change, undone ? change.Before : change.After);
            }
        }
    }

    /// <summary>Whether what a change is of is this now. A file that's gone has no values.</summary>
    private bool IsNow(ValueChange change, string? value) => change.IsFile
        ? values.Text(change.File) == value
        : JsonValues.Same(values.Text(change.File) is null ? null : values.Get(change.File, change.Path), value);

    private static IReadOnlyList<ValueChange> Changes(JournalEntry? entry) => entry?.Changes ?? [];

    /// <summary>Whether two changes are of the same value, or one is of a value inside the other's.</summary>
    private static bool Touch(ValueChange one, ValueChange other) =>
        one.File == other.File && one.Path.Zip(other.Path).All(keys => keys.First == keys.Second);
}
