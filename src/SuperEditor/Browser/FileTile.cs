using Super.Ui;
using SuperEditor.Hierarchy;

namespace SuperEditor.Browser;

/// <summary>A file or a folder as a tile: a small picture of it, or a drawing of what it is while it has none, with its name under it.</summary>
internal sealed record FileTile(ContentBrowser Files, Thumbnails Thumbnails, ContentItem Item, float Width, float Height) : UiView
{
    public const float Inset = 6f;

    /// <summary>How big the drawing is on a tile this wide.</summary>
    public static float GlyphOf(float width) => MathF.Round(width * 0.5f);

    /// <summary>A file or a folder that a click selects and that can be dragged, the same for a tile and a row.</summary>
    public static UiView Pickable(ContentBrowser files, ContentItem item, Func<PressState, UiView> look, bool selected, ThemeColors colors) =>
        EditorLook.Clickable(look, () => files.Click(item))
            .Draggable(new CarriedFile(item.Path, item.Kind), EditorLook.Tip(item.Name, colors))
            .Semantics(UiRole.Option, item.Name, FileLook.NameOf(item.Kind).One, selected)
            .Id(ContentGridPanel.ItemId(item.Path));

    protected override UiView Build()
    {
        bool selected = Use(() => Files.Selected == Item.Path);
        var picture = Use(() => Thumbnails.Of(Item));
        var colors = Environment.Theme.Colors;
        float size = GlyphOf(Width);
        return Pickable(
            Files,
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
            selected,
            colors)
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
        return FileTile.Pickable(
            Files,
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
            selected,
            colors);
    }
}
