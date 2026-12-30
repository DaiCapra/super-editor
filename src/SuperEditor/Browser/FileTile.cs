using Super.Ui;
using SuperEditor.Hierarchy;

namespace SuperEditor.Browser;

/// <summary>A file or a folder as a tile: a small picture of it, or a drawing of what it is while it has none, with its name under it.</summary>
internal sealed record FileTile(ContentBrowser Files, FileEdits Edits, Thumbnails Thumbnails, ContentItem Item, float Width, float Height) : UiView
{
    public const float Inset = 6f;

    /// <summary>How big the drawing is on a tile this wide.</summary>
    public static float GlyphOf(float width) => MathF.Round(width * 0.5f);

    /// <summary>A file or a folder that a click selects and that can be dragged, the same for a tile and a row.</summary>
    public static UiView Pickable(ContentBrowser files, FileEdits edits, ContentItem item, Func<PressState, UiView> look, bool selected)
    {
        var carried = new CarriedFile(item.Path, item.Kind);
        return EditorLook.Clickable(look, () => files.Click(item))
            .Draggable(carried, new CarriedFileTip(files, carried, item.Name))
            .Semantics(UiRole.Option, item.Name, FileLook.NameOf(item.Kind).One, selected)
            .ContextMenu(Actions(files, edits, item))
            .Id(ContentGridPanel.ItemId(item.Path));
    }

    /// <summary>What can be done with a file.</summary>
    private static MenuItem[] Actions(ContentBrowser files, FileEdits edits, ContentItem item) =>
    [
        new MenuItem("Open", () => files.Open(item)) { Disabled = !ContentBrowser.CanOpen(item) },
        .. item.Kind is FileKind.Scene or FileKind.Prefab ? [new MenuItem("Place in the open scene", () => edits.Place(item)) { Disabled = !edits.CanPlace(item) }] : Array.Empty<MenuItem>(),
        .. item.Kind == FileKind.Prefab ? [new MenuItem("New variant", () => edits.AddVariant(item))] : Array.Empty<MenuItem>(),
        .. item.Kind == FileKind.Scene ? [new MenuItem("Turn into prefab", () => edits.Convert(item))] : Array.Empty<MenuItem>(),
        .. FileEdits.CanRename(item) ? [new MenuItem("Rename", () => edits.Rename(item))] : Array.Empty<MenuItem>(),
    ];

    protected override UiView Build()
    {
        bool selected = Use(() => Files.Selected == Item.Path);
        var picture = Use(() => Thumbnails.Of(Item));
        var colors = Environment.Theme.Colors;
        float size = GlyphOf(Width);
        if (Use(() => Edits.Renaming == Item.Path))
        {
            return new VStack(HorizontalAlignment.Center, Inset)
            {
                picture is null ? FileLook.Glyph(Item.Kind, size) : new Image(picture, ImageFit.Contain).Frame(size, size),
                new NameField(Edits, Item.Name, ContentGridPanel.NameId),
            }
            .Padding(Inset)
            .Frame(width: Width - Inset, height: Height - Inset, alignment: Alignment.Top)
            .Background(EditorLook.Accent)
            .CornerRadius(5f)
            .Id(ContentGridPanel.ItemId(Item.Path))
            .Frame(width: Width, height: Height, alignment: Alignment.TopLeading);
        }

        return Pickable(
            Files,
            Edits,
            Item,
            look => new VStack(HorizontalAlignment.Center, Inset)
            {
                picture is null ? FileLook.Glyph(Item.Kind, size) : new Image(picture, ImageFit.Contain).Frame(size, size).Id(ContentGridPanel.PictureId(Item.Path)),
                new Text(Item.Name).FontSize(12f).Foreground(EditorLook.RowInk(selected, colors)).LineLimit(2).TextAlign(TextAlignment.Center),
            }
            .Padding(Inset)
            .Frame(width: Width - Inset, height: Height - Inset, alignment: Alignment.Top)
            .Background(selected ? EditorLook.Accent : look.Hovered ? colors.Hover : default)
            .CornerRadius(5f),
            selected)
        .Frame(width: Width, height: Height, alignment: Alignment.TopLeading);
    }
}

/// <summary>
/// A file or a folder as a row of the list, with where it is when that's under the open folder. A row is too low for a
/// picture of the file to say more than the drawing of its kind.
/// </summary>
internal sealed record FileLine(ContentBrowser Files, FileEdits Edits, ContentItem Item) : UiView
{
    protected override UiView Build()
    {
        bool selected = Use(() => Files.Selected == Item.Path);
        bool below = Use(() => Files.Folder != Item.Folder);
        var colors = Environment.Theme.Colors;
        if (Use(() => Edits.Renaming == Item.Path))
        {
            return new HStack(VerticalAlignment.Center, 8f) { FileLook.Glyph(Item.Kind, 14f), new NameField(Edits, Item.Name, ContentGridPanel.NameId) }
                .Padding(8f, 0f)
                .AsRow(HierarchyPanel.RowHeight, selected, false, colors)
                .Id(ContentGridPanel.ItemId(Item.Path));
        }

        return FileTile.Pickable(
            Files,
            Edits,
            Item,
            look => new HStack(VerticalAlignment.Center, 8f)
            {
                FileLook.Glyph(Item.Kind, 14f),
                new Text(Item.Name).FontSize(13f).Foreground(EditorLook.RowInk(selected, colors)).LineLimit(1),
                below ? EditorLook.Note(Item.Folder).LineLimit(1) : null,
                new Spacer(),
                Item.Kind == FileKind.Folder ? null : EditorLook.Note(FileLook.Size(Item.Size)).LineLimit(1),
            }
            .Padding(8f, 0f)
            .AsRow(HierarchyPanel.RowHeight, selected, look.Hovered, colors),
            selected);
    }
}
