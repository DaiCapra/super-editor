using Super.Ui;
using SuperEditor.Hierarchy;

namespace SuperEditor.Browser;

/// <summary>A file or a folder as a tile: a small picture of it, or a drawing of what it is while it has none, with its name under it.</summary>
internal sealed record FileTile(ContentBrowser Files, Thumbnails Thumbnails, ContentItem Item, float Width, float Height) : UiView
{
    public const float Inset = 6f;

    /// <summary>How big the drawing is on a tile this wide.</summary>
    public static float GlyphOf(float width) => MathF.Round(width * 0.5f);

    protected override UiView Build()
    {
        bool selected = Use(() => Files.Selected == Item.Path);
        var picture = Use(() => Thumbnails.Of(Item));
        var colors = Environment.Theme.Colors;
        float size = GlyphOf(Width);
        return EditorLook.Clickable(
            look => new VStack(HorizontalAlignment.Center, Inset)
            {
                picture is null ? FileLook.Glyph(Item.Kind, size) : new Image(picture, ImageFit.Contain).Frame(size, size).Id(ContentGridPanel.PictureId(Item.Path)),
                new Text(Item.Name).FontSize(12f).Foreground(EditorLook.RowInk(selected, colors)).LineLimit(2).TextAlign(TextAlignment.Center),
            }
            .Padding(Inset)
            .Frame(width: Width - Inset, height: Height - Inset, alignment: Alignment.Top)
            .Background(selected ? EditorLook.Accent : look.Hovered ? colors.Hover : default)
            .CornerRadius(5f),
            () => Files.Click(Item))
        .Draggable(new CarriedFile(Item.Path, Item.Kind), EditorLook.Tip(Item.Name, colors))
        .Semantics(UiRole.Option, Item.Name, FileLook.NameOf(Item.Kind).One, selected)
        .Id(ContentGridPanel.ItemId(Item.Path))
        .Frame(width: Width, height: Height, alignment: Alignment.TopLeading);
    }
}

/// <summary>
/// A file or a folder as a row of the list, with where it is when that's under the open folder. A row is too low for a
/// picture of the file to say more than the drawing of its kind.
/// </summary>
internal sealed record FileLine(ContentBrowser Files, ContentItem Item) : UiView
{
    protected override UiView Build()
    {
        bool selected = Use(() => Files.Selected == Item.Path);
        bool below = Use(() => Files.Folder != Item.Folder);
        var colors = Environment.Theme.Colors;
        return EditorLook.Clickable(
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
            () => Files.Click(Item))
        .Draggable(new CarriedFile(Item.Path, Item.Kind), EditorLook.Tip(Item.Name, colors))
        .Semantics(UiRole.Option, Item.Name, FileLook.NameOf(Item.Kind).One, selected)
        .Id(ContentGridPanel.ItemId(Item.Path));
    }
}
