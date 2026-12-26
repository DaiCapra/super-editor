namespace SuperEditor.Browser;

/// <summary>
/// Reads the selected file in the background, and keeps what that gave for as long as the file is selected. A file that
/// changes on disk is read again, and what it gave before stays until then. One file is read at a time, so going fast
/// through a folder of big files doesn't start to read them all.
/// </summary>
/// <param name="read">Reads a file, given its name and where it is. What it throws says why it can't to a person.</param>
internal sealed class FilePreviewReading<T>(Func<string, string, T> read)
    where T : class
{
    private Task<T>? _reading;

    /// <summary>The file that was read last, or that's being read, as it was then.</summary>
    private ContentItem? _asked;

    /// <summary>The path of the file that <see cref="Value"/> or <see cref="Problem"/> is of, or null when there's neither.</summary>
    private string? _path;

    /// <summary>What reading the file gave, or null while there's nothing.</summary>
    public T? Value { get; private set; }

    /// <summary>Why the file can't be read, or null.</summary>
    public string? Problem { get; private set; }

    /// <summary>Whether a file is the one this has something of.</summary>
    public bool Has(ContentItem item) => item.Path == _path;

    /// <summary>Goes on to the selected file, or to none. Returns whether there's something else to show than before.</summary>
    public bool Follow((ContentItem Item, string File)? selected)
    {
        string? path = selected?.Item.Path;
        bool changed = _path is not null && _path != path;
        if (changed)
        {
            Take(null, null, null);
        }

        if (_reading is { IsCompleted: true } done)
        {
            _reading = null;
            if (_asked!.Path == path)
            {
                Take(path, done.IsCompletedSuccessfully ? done.Result : null, done.Exception?.InnerException?.Message);
                changed = true;
            }
        }

        if (_reading is null)
        {
            // What was let go of is read again when it's selected again.
            if (_path is null)
            {
                _asked = null;
            }

            if (selected is var (item, file) && item != _asked)
            {
                _asked = item;
                _reading = Task.Run(() => read(item.Name, file));
            }
        }

        return changed;
    }

    private void Take(string? path, T? value, string? problem) => (_path, Value, Problem) = (path, value, problem);
}
