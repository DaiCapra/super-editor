using SuperEditor.Records;

namespace SuperEditor.Browser;

/// <summary>
/// Which record's form shows beside the files, in place of what there is to know about the file. It stays while the
/// person looks through the folders for something to drag onto it, and goes once another file is selected.
/// </summary>
/// <param name="records">The records as this form has them. They're not the Records tab's, so what's selected there stays selected.</param>
internal sealed class FileForm(ContentBrowser files, RecordSession records)
{
    private string? _selected;
    private (string Folder, IReadOnlySet<FileKind> Filter) _place;

    /// <summary>Whether there's a form to show.</summary>
    public bool Shows => records.Showing && records.Open is not null;

    /// <summary>Keeps up with what's selected among the files. It's called once a tick.</summary>
    public void Follow()
    {
        if (!files.Showing)
        {
            if (records.Showing)
            {
                records.Show(false);
            }

            return;
        }

        var place = (files.Folder, files.Filter);
        bool moved = place != _place;
        _place = place;
        if (files.Selected == _selected)
        {
            // The files are back after something else had their place.
            if (!records.Showing && records.Selected is not null)
            {
                records.Show(true);
            }

            return;
        }

        _selected = files.Selected;
        switch (files.Item?.Kind)
        {
            case FileKind.Record:
                records.RevealFile(ContentFolder.InProject(_selected!));
                break;

            // A folder is on the way to another file, and going to one or asking for a kind of file leaves nothing selected.
            case FileKind.Folder:
            case null when moved:
                break;
            default:
                records.Select(null);
                records.Show(false);
                break;
        }
    }
}
