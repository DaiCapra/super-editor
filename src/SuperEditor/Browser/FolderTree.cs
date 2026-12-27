using SuperEditor.Commands;
using SuperEditor.Hierarchy;
using SuperEditor.Records;

namespace SuperEditor.Browser;

/// <summary>One row of the content browser's tree of folders.</summary>
/// <param name="Path">The folder's path from the content folder, which itself is an empty text.</param>
public sealed record FolderRow(string Path, int Depth, bool HasChildren, bool Open)
{
    public string Name => Path.Length == 0 ? RecordFolder.ContentFolder : ContentFiles.NameOf(Path);
}

/// <summary>The content browser's tree of folders: which there are, and which of them show their own folders.</summary>
internal sealed class FolderTree
{
    /// <summary>The folders whose own folders show in the tree.</summary>
    private readonly HashSet<string> _opened = new(StringComparer.Ordinal) { "" };

    private IReadOnlyList<string> _folders = [];

    /// <summary>The tree's rows, those under a closed folder left out. It's a new list whenever it changes.</summary>
    public IReadOnlyList<FolderRow> Rows { get; private set; } = [];

    /// <summary>Takes in the folders that there are now.</summary>
    public void Take(IReadOnlyList<string> folders)
    {
        _folders = folders;
        MakeRows();
    }

    /// <summary>Has every folder above this one show its own, from the next time the folders are taken in.</summary>
    public void OpenTo(string folder) => _opened.UnionWith(ContentFolder.DownTo(ContentFolder.Above(folder)));

    /// <summary>Shows a folder's own folders, or hides them.</summary>
    public void Fold(string folder)
    {
        _opened.SymmetricExceptWith([folder]);
        MakeRows();
    }

    private void MakeRows()
    {
        var under = _folders.Where(folder => folder.Length > 0).OrderBy(folder => folder, HierarchyRows.ByName).ToLookup(ContentFolder.Above);
        var rows = new List<FolderRow>();
        if (_folders.Count > 0)
        {
            Add("", 0);
        }

        if (!rows.SequenceEqual(Rows))
        {
            Rows = rows;
        }

        void Add(string folder, int depth)
        {
            bool open = _opened.Contains(folder);
            rows.Add(new FolderRow(folder, depth, under.Contains(folder), open));
            foreach (string inside in open ? under[folder] : [])
            {
                Add(inside, depth + 1);
            }
        }
    }
}
