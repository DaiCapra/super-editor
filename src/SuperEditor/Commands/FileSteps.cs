using SuperEditor.Files;

namespace SuperEditor.Commands;

/// <summary>
/// Changes files one after another so that all of it can be taken back when a later one fails. A step that fails has
/// changed nothing itself.
/// </summary>
internal sealed class FileSteps
{
    /// <summary>How many times a file is tried before it counts as one that can't be moved, a second in all, as when one is written.</summary>
    private const int Tries = 40;
    private static readonly TimeSpan BetweenTries = TimeSpan.FromMilliseconds(25);

    /// <summary>What takes each step back, the last on top.</summary>
    private readonly Stack<Action> _back = new();

    /// <summary>The files that were taken away, under the names they wait by until every step is done.</summary>
    private readonly List<string> _aside = [];

    /// <summary>Gives a file this text, or takes it away for null.</summary>
    /// <param name="before">The text it has now, or null when it isn't there.</param>
    public void Write(string file, string? before, string? now)
    {
        MakeFolderOf(file);
        Put(file, now);
        _back.Push(() => Put(file, before));
    }

    /// <summary>
    /// Copies a file to a name nothing has. It goes there under another name first, so nothing finds it half written.
    /// </summary>
    public void Copy(string from, string to)
    {
        MakeFolderOf(to);
        string temporary = Temporary(to);
        try
        {
            File.Copy(from, temporary);
            Again(() => File.Move(temporary, to));
        }
        catch
        {
            TextFiles.Try(() => Delete(temporary));
            throw;
        }

        _back.Push(() => Delete(to));
    }

    /// <summary>
    /// Gives a file a name that's the same but for the case of its letters. A system that takes the two for one has no
    /// room for a copy.
    /// </summary>
    public void Recase(string from, string to)
    {
        Again(() => File.Move(from, to));
        _back.Push(() => Again(() => File.Move(to, from)));
    }

    /// <summary>Takes a file away. It waits beside where it was until <see cref="Done"/>, so putting it back can't run out of room.</summary>
    public void TakeAway(string file)
    {
        string aside = Temporary(file);
        Again(() => File.Move(file, aside));
        _aside.Add(aside);
        _back.Push(() => Again(() => File.Move(aside, file)));
    }

    /// <summary>Takes every step back, the last first. One that can't be doesn't keep the others from it.</summary>
    public void Back()
    {
        while (_back.TryPop(out var step))
        {
            TextFiles.Try(step);
        }
    }

    /// <summary>
    /// Ends it, so that nothing can be taken back any more. A folder that a file was taken from and that has nothing left
    /// in it goes too, as git keeps none of those either.
    /// </summary>
    /// <param name="top">The folder that stays whatever is in it, with all that aren't under it.</param>
    public void Done(string top)
    {
        foreach (string aside in _aside)
        {
            TextFiles.Try(() => Delete(aside));
            string? folder = Path.GetDirectoryName(aside);
            while (folder is not null && folder.StartsWith(top + Path.DirectorySeparatorChar, StringComparison.Ordinal) && TextFiles.Try(() => Directory.Delete(folder)))
            {
                folder = Path.GetDirectoryName(folder);
            }
        }
    }

    /// <summary>Makes the folder a file goes in, with the ones above it. What was made goes again when the steps are taken back.</summary>
    private void MakeFolderOf(string file)
    {
        var missing = new List<string>();
        for (string? folder = Path.GetDirectoryName(file); folder is not null && !Directory.Exists(folder); folder = Path.GetDirectoryName(folder))
        {
            missing.Add(folder);
        }

        if (missing.Count > 0)
        {
            _back.Push(() => missing.ForEach(Directory.Delete));
            Directory.CreateDirectory(missing[0]);
        }
    }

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

    /// <summary>Deletes a file, also one that may only be read, as some version control leaves them.</summary>
    private static void Delete(string file)
    {
        if (File.Exists(file))
        {
            File.SetAttributes(file, FileAttributes.Normal);
            File.Delete(file);
        }
    }

    /// <summary>
    /// Does something to a file that another program may have open for a moment, such as a virus scanner. The last try says
    /// why it failed.
    /// </summary>
    private static void Again(Action act)
    {
        for (int tries = 1; tries < Tries; tries++)
        {
            if (TextFiles.Try(act))
            {
                return;
            }

            Thread.Sleep(BetweenTries);
        }

        act();
    }

    /// <summary>A name beside a file that nothing has. It starts with a dot, so the engine and the editor pass it over.</summary>
    private static string Temporary(string file) => Path.Combine(Path.GetDirectoryName(file)!, $".{Path.GetFileName(file)}.{Guid.NewGuid():N}.tmp");
}
