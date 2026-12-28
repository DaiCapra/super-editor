using System.Text;
using SuperEditor.Files;
using SuperEditor.Records;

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

    /// <summary>The files that have another name now, each by that name, with the one it has on disk.</summary>
    private readonly Dictionary<string, string> _moved = new(StringComparer.Ordinal);

    /// <summary>What was changed, in the order it was.</summary>
    public IReadOnlyList<ValueChange> Changes => _changes;

    /// <summary>Forgets what was noted so far. The files keep it, so it's for a change that has no place in the history.</summary>
    public void ForgetChanges() => _changes.Clear();

    /// <summary>A whole file's text, or null when there's no such file.</summary>
    public string? Text(string file) => Look(file).Now;

    /// <summary>
    /// Reads many files on several threads at once, for a command that looks through all of them. One that can't be read is
    /// left for whoever asks for its text.
    /// </summary>
    public void ReadTogether(IEnumerable<string> files)
    {
        string[] unread = [.. files.Where(file => !_files.ContainsKey(file)).Distinct()];
        var read = new FileText?[unread.Length];
        Parallel.For(0, unread.Length, i => TextFiles.Try(() => read[i] = OnDisk(unread[i])));
        foreach (var (file, text) in unread.Zip(read).Where(pair => pair.Second is not null))
        {
            _files[file] = text!;
        }
    }

    /// <summary>Whether there's a file of this name, in this case, which needn't be one with text in it.</summary>
    public bool Exists(string file) =>
        _files.TryGetValue(file, out var known) ? known.Now is not null
        : _moved.ContainsKey(file) || (!IsLeft(file) && project.Called(file) == file && File.Exists(project.FileOf(file)));

    /// <summary>
    /// What's in the way of a new file of this name: a file or a folder that has it, in any case, or null when nothing is.
    /// </summary>
    /// <param name="but">A file that isn't in the way, as it's the one that gets the name.</param>
    public string? Taken(string file, string but) =>
        Exists(file) ? file : project.Called(file) is { } there && there != but && !IsLeft(there) ? there : null;

    /// <summary>
    /// Gives a file another name, which can be in another folder. What's in it stays, so it can be any file. One that's in
    /// the way is never written over.
    /// </summary>
    public void Move(string file, string to)
    {
        if (!Exists(file))
        {
            throw new CommandRefused($"There's no {file} in the project.");
        }

        if (Taken(to, file) is { } there)
        {
            throw new CommandRefused($"There's a {there} already. Nothing is ever written over it.");
        }

        // A file that has its old name again is back where it was.
        string disk = _moved.Remove(file, out string? from) ? from : file;
        if (disk != to)
        {
            _moved[to] = disk;
        }

        _files.Remove(to);
        if (_files.Remove(file, out var text))
        {
            _files[to] = text;
        }

        _changes.Add(new ValueChange(file, []) { MovedTo = to });
    }

    /// <summary>Whether the file that has this name on disk has another now.</summary>
    private bool IsLeft(string file) => _moved.ContainsValue(file);

    /// <summary>Makes a file with this text, or gives one that's there this text, or takes it away for null.</summary>
    public void SetText(string file, string? text)
    {
        if (text is not null && IsLeft(file))
        {
            throw new InvalidOperationException($"{file} is moved away by the same command, which takes it away last.");
        }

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
    /// The values at several paths as their file writes them, each null where there's none, in one reading of the file. A
    /// big scene can name one model hundreds of times.
    /// </summary>
    public IReadOnlyList<string?> GetEach(string file, IEnumerable<IReadOnlyList<string>> paths)
    {
        string text = Open(file);
        var top = Working(file, JsonOutline.Read);
        return [.. paths.Select(path => path.Aggregate((JsonPlace?)top, (holder, key) => holder?.IndexOf(key) is >= 0 and var index ? holder.Members[index].Value : null)?.In(text))];
    }

    /// <summary>Sets several values that are there, in one reading of the file. None may be inside another.</summary>
    public void SetEach(string file, IReadOnlyList<(IReadOnlyList<string> Path, string Json)> values)
    {
        string text = Open(file);
        var top = Working(file, JsonOutline.Read);
        var places = values.Select(value => (Place: Place(file, top, value.Path), value.Path, value.Json)).OrderBy(value => value.Place.Start);
        var changed = new StringBuilder();
        int end = 0;
        foreach (var (place, path, json) in places)
        {
            changed.Append(text, end, place.Start - end).Append(json);
            end = place.End;
            _changes.Add(new ValueChange(file, path, place.In(text), json));
        }

        Look(file).Now = changed.Append(text, end, text.Length - end).ToString();
    }

    /// <summary>Where a value that's there stands in a file.</summary>
    private static JsonPlace Place(string file, JsonPlace top, IReadOnlyList<string> path)
    {
        var place = top;
        for (int keys = 1; keys <= path.Count; keys++)
        {
            if (place.Members.Count(member => member.Key == path[keys - 1]) > 1)
            {
                throw Twice(file, [.. path.Take(keys)]);
            }

            place = place.Members[place.IndexOf(path[keys - 1])].Value;
        }

        return place;
    }

    private static CommandRefused Twice(string file, IReadOnlyList<string> at) =>
        new($"{Name(file, at)} is there twice, so it isn't clear which is meant. Take one of them out by hand first.");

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
        var steps = new FileSteps();
        try
        {
            // New files come first and old ones go last, so a running game never finds something named that isn't there. Only
            // a name in another case can't be there beside the old one.
            foreach (var (to, from) in _moved)
            {
                Action<string, string> move = to.Equals(from, StringComparison.OrdinalIgnoreCase) ? steps.Recase : steps.Copy;
                move(project.FileOf(from), project.FileOf(to));
            }

            foreach (var (name, text) in _files.Where(file => file.Value.Now != file.Value.Before).OrderBy(file => (file.Value.Now is null, file.Value.Before is not null)))
            {
                steps.Write(project.FileOf(name), text.Before, text.Now);
            }

            foreach (var (to, from) in _moved.Where(move => !move.Key.Equals(move.Value, StringComparison.OrdinalIgnoreCase)))
            {
                steps.TakeAway(project.FileOf(from));
            }

            record();
        }
        catch (Exception exception) when (TextFiles.IsFailure(exception))
        {
            steps.Back();
            throw;
        }

        steps.Done(project.FileOf(RecordFolder.ContentFolder));
    }

    /// <summary>What a sentence calls a value, such as <c>entities.door.model in content/scenes/crypt.scene</c>.</summary>
    public static string Name(string file, IReadOnlyList<string> path) => path.Count == 0 ? file : $"{string.Join('.', path)} in {file}";

    private void Change(string file, IReadOnlyList<string> path, Func<string, string> change)
    {
        for (int keys = 1; keys <= path.Count; keys++)
        {
            string[] at = [.. path.Take(keys)];
            if (Siblings(file, at).Count(key => key == at[^1]) > 1)
            {
                throw Twice(file, at);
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
            text = OnDisk(file);
            _files[file] = text;
        }

        return text;
    }

    /// <summary>A file as it's on disk. One that has another name now is no longer there under the one it has on disk.</summary>
    private FileText OnDisk(string file)
    {
        string full = project.FileOf(_moved.GetValueOrDefault(file, file));
        return new FileText((_moved.ContainsKey(file) || !IsLeft(file)) && File.Exists(full) ? TextFiles.Read(full) : null);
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
