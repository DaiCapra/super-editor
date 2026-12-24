using SuperEditor.Files;

namespace SuperEditor.Commands;

/// <summary>
/// The values in a project's files, as a command reads and changes them, with a note of each change. The files are
/// changed in memory until <see cref="Write"/>, so a command that stops half way leaves them as they were. A file is
/// named by its path from the project's folder with forward slashes, and a value by the keys that lead to it from the
/// top of the file.
/// </summary>
public sealed class RecordedValues(ProjectFolder project)
{
    private readonly Dictionary<string, FileText> _files = new(StringComparer.Ordinal);
    private readonly List<ValueChange> _changes = [];

    /// <summary>What was changed, in the order it was.</summary>
    public IReadOnlyList<ValueChange> Changes => _changes;

    /// <summary>A whole file's text, or null when there's no such file.</summary>
    public string? Text(string file) => Look(file).Now;

    /// <summary>Makes a file with this text, or gives one that's there this text, or takes it away for null.</summary>
    public void SetText(string file, string? text)
    {
        var known = Look(file);
        if (known.Now != text)
        {
            _changes.Add(new ValueChange(file, [], known.Now, text));
            known.Now = text;
        }
    }

    /// <summary>The value as its file writes it, or null when there's none.</summary>
    public string? Get(string file, IReadOnlyList<string> path) => Working(file, text => JsonText.Get(text, path));

    /// <summary>
    /// Sets a value, and says whether that changed anything: it doesn't when the value is the same already, compared as
    /// JSON. Objects that are missing on the way are made.
    /// </summary>
    /// <param name="order">The order of the keys of the object that gets a new key, which says where among them it goes.</param>
    /// <param name="notes">The comments that go with a new key.</param>
    public bool Set(string file, IReadOnlyList<string> path, string json, IReadOnlyList<string>? order = null, JsonNotes? notes = null)
    {
        if (Get(file, path) is { } before)
        {
            if (JsonValues.Same(before, json))
            {
                return false;
            }

            Change(file, path, text => JsonText.Set(text, path, json));
            _changes.Add(new ValueChange(file, path, before, json));
            return true;
        }

        // With objects missing on the way, the change is the first of them with the value inside, so that taking it back
        // leaves no empty object behind.
        string[] at = [.. path];
        while (at.Length > 1 && Get(file, at[..^1]) is null)
        {
            at = at[..^1];
        }

        if (at.Length > 1 && !JsonValues.IsObject(Get(file, at[..^1])))
        {
            throw new CommandRefused($"{Name(file, at[..^1])} isn't an object, so there's no {at[^1]} in it. Set it as a whole.");
        }

        string was = Open(file);
        Change(file, path, text => JsonText.Set(text, path, json, order, notes));

        // With an object made on the way, the comments are inside it and so in what's noted already.
        bool noted = notes is { IsEmpty: false } && at.Length == path.Count;
        var added = new ValueChange(file, at, After: Get(file, at), Next: KeyAfter(file, at)) { Notes = noted ? notes : null };
        _changes.Add(added with { Room = JsonText.Room(was, Open(file), at, added.Above) });
        return true;
    }

    /// <summary>
    /// Removes a value and its key, and says whether it was there. With <paramref name="above"/> the comments on the
    /// lines right above it go too, as they're about something that's gone.
    /// </summary>
    public bool Remove(string file, IReadOnlyList<string> path, bool above = false)
    {
        if (Get(file, path) is not { } before)
        {
            return false;
        }

        string was = Open(file);
        string? next = KeyAfter(file, path);
        var notes = Notes(file, path);
        notes = above ? notes : notes with { Above = [] };
        JsonCut? cut = null;
        Change(file, path, text =>
        {
            (string without, cut) = JsonText.Cut(text, path, above);
            return without;
        });

        var removed = new ValueChange(file, path, before, Next: next) { Notes = notes.IsEmpty ? null : notes };
        bool plain = SetAgain(Open(file), removed) == was;
        _changes.Add(plain ? removed : removed with { Cut = cut });
        return true;
    }

    /// <summary>Calls the key of a value that's there something else. The value stays as and where it is.</summary>
    public void Rename(string file, IReadOnlyList<string> path, string key)
    {
        Change(file, path, text => JsonText.Rename(text, path, key));
        _changes.Add(new ValueChange(file, path) { Renamed = key });
    }

    /// <summary>The comments written for a value that's there, which go along when it's moved.</summary>
    public JsonNotes Notes(string file, IReadOnlyList<string> path) => Working(file, text => JsonText.Notes(text, path));

    /// <summary>
    /// Puts a removed value back to the character. Where what stood around it has changed since, it's set again in the
    /// same place among the keys instead.
    /// </summary>
    public void PutBack(ValueChange removed)
    {
        Change(removed.File, removed.Path, text =>
            (removed.Cut is { } cut ? JsonText.PutBack(text, removed.Path, removed.Before!, cut, removed.Next) : null) ?? SetAgain(text, removed));
        _changes.Add(new ValueChange(removed.File, removed.Path, After: removed.Before, Next: removed.Next) { Notes = removed.Notes });
    }

    /// <summary>Takes an added value out to the character. Where what stands around it has changed since, that stays.</summary>
    public void TakeOut(ValueChange added)
    {
        Change(added.File, added.Path, text => JsonText.TakeOut(text, added.Path, added.Room, added.Above));
        _changes.Add(new ValueChange(added.File, added.Path, added.After, Next: added.Next) { Notes = added.Notes });
    }

    private static string SetAgain(string text, ValueChange removed) =>
        JsonText.Set(text, removed.Path, removed.Before!, removed.Order, removed.Notes);

    /// <summary>
    /// Writes the files that changed, and then has <paramref name="record"/> note it in the history. When either can't
    /// be done the files are put back, as a change that isn't in the history couldn't be undone.
    /// </summary>
    public void Write(Action record)
    {
        var written = new List<(string File, string? Before)>();
        try
        {
            // New files come first and old ones go last, so a running game never finds something named that isn't there.
            foreach (var (name, text) in _files.Where(file => file.Value.Now != file.Value.Before).OrderBy(file => (file.Value.Now is null, file.Value.Before is not null)))
            {
                string file = project.FileOf(name);
                Put(file, text.Now);
                written.Add((file, text.Before));
            }

            record();
        }
        catch (Exception exception) when (TextFiles.IsFailure(exception))
        {
            foreach (var (file, before) in written.AsEnumerable().Reverse())
            {
                Put(file, before);
            }

            throw;
        }
    }

    /// <summary>What a sentence calls a value, such as <c>entities.door.model in content/scenes/crypt.json</c>.</summary>
    public static string Name(string file, IReadOnlyList<string> path) => path.Count == 0 ? file : $"{string.Join('.', path)} in {file}";

    private static void Put(string file, string? text)
    {
        if (text is null)
        {
            File.Delete(file);
        }
        else
        {
            TextFiles.Write(file, text);
        }
    }

    private void Change(string file, IReadOnlyList<string> path, Func<string, string> change)
    {
        for (int keys = 1; keys <= path.Count; keys++)
        {
            string[] at = [.. path.Take(keys)];
            if (Siblings(file, at).Count(key => key == at[^1]) > 1)
            {
                throw new CommandRefused($"{Name(file, at)} is there twice, so it isn't clear which is meant. Take one of them out by hand first.");
            }
        }

        Look(file).Now = Working(file, change);
    }

    private string? KeyAfter(string file, IReadOnlyList<string> path) =>
        Siblings(file, path).SkipWhile(key => key != path[^1]).Skip(1).FirstOrDefault();

    /// <summary>The keys of the object that a path's last key goes in, which for a path of one key is the whole file.</summary>
    private IReadOnlyList<string> Siblings(string file, IReadOnlyList<string> path) =>
        JsonValues.Keys(Get(file, [.. path.SkipLast(1)]));

    /// <summary>The text of a file that has to be there.</summary>
    private string Open(string file) => Look(file).Now ?? throw new CommandRefused($"There's no {file} in the project.");

    private FileText Look(string file)
    {
        if (!_files.TryGetValue(file, out var text))
        {
            string full = project.FileOf(file);
            text = new FileText(File.Exists(full) ? TextFiles.Read(full) : null);
            _files[file] = text;
        }

        return text;
    }

    /// <summary>Does something with a file's JSON, and refuses the command when it isn't JSON that can be worked with.</summary>
    private T Working<T>(string file, Func<string, T> work)
    {
        try
        {
            return work(Open(file));
        }
        catch (JsonTextException exception)
        {
            throw new CommandRefused($"{file} can't be read, so it has to be fixed by hand first. {exception.Message}");
        }
    }

    /// <summary>A file's text on disk and after the command's changes. Either is null for no file.</summary>
    private sealed class FileText(string? before)
    {
        public string? Before { get; } = before;

        public string? Now { get; set; } = before;
    }
}
