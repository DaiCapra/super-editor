using SuperEditor.Browser;
using SuperEditor.Commands;

namespace SuperEditor.Palette;

/// <summary>Something the command palette lists: a command to run, or a file to open.</summary>
/// <param name="RowId">The id of its row.</param>
public abstract record PaletteMatch(string RowId);

/// <summary>A command in the palette's list.</summary>
public sealed record CommandMatch(EditorCommand Command) : PaletteMatch(CommandPalette.RowId(Command.Name));

/// <summary>A file of the project in the palette's list.</summary>
public sealed record FileMatch(ContentItem Item) : PaletteMatch(CommandPalette.FileRowId(Item.Path))
{
    private readonly string _bareName = Path.GetFileNameWithoutExtension(Item.Name);
    private readonly string _barePath = Path.ChangeExtension(Item.Path, null);

    /// <summary>Whether it's a scene or a record, which has a place in the editor where it's edited.</summary>
    public bool IsEdited => Item.Kind is FileKind.Scene or FileKind.Prefab or FileKind.Record;

    /// <summary>What it's called: a record or a scene as commands name it, and any other file with its extension.</summary>
    public string Name => IsEdited ? _bareName : Item.Name;

    /// <summary>
    /// How well it fits, as <see cref="NameSearch"/> counts, or null when it doesn't. A slash means that its path is
    /// being typed. A file of no known kind, such as the settings a model is cooked with, comes after everything that
    /// fits by its name, as most of them are called after a file that's more likely meant.
    /// </summary>
    internal int? Rank(string[] words)
    {
        int? byPath = words.All(word => NameSearch.Holds(Item.Path, word)) ? NameSearch.Elsewhere : null;
        return Item.Kind == FileKind.Other ? byPath
            : words.Any(word => word.Contains('/')) ? NameSearch.Rank(Item.Path, _barePath, words)
            : NameSearch.Rank(Name, _bareName, words) ?? byPath;
    }
}
