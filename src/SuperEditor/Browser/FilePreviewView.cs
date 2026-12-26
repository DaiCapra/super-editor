using Super;
using Super.Ui;
using SuperEditor.Icons;
using SuperEditor.Properties;
using SuperEditor.SceneView;
using SuperEditor.Settings;

namespace SuperEditor.Browser;

/// <summary>A file's preview in the panel on the right: as wide as the panel, with what reading it told under it.</summary>
public sealed record FilePreviewView(FilePreview Preview, ContentItem Item) : UiView
{
    public const string PictureId = "file-picture";
    public const string PlayId = "file-play";
    public const string NoteId = "file-preview-note";
    public const string FactId = "file-fact";

    private const float Width = EditorLayout.PropertiesWidth - 2f * PropertiesPanel.Inset;

    /// <summary>The tallest a picture gets for each unit of its width, so what there's to know about it stays in sight.</summary>
    private const float Tallest = 1.25f;

    protected override UiView Build()
    {
        var looks = Use(() => Preview.Look(Item));
        var note = looks.Note is { } why ? EditorLook.Note(why).Id(NoteId) : null;
        var fact = looks.Fact is { } told ? EditorLook.Note(told).Id(FactId) : null;
        if (Item.Kind == FileKind.Sound)
        {
            return new VStack(HorizontalAlignment.Leading, 8f)
            {
                new HStack(VerticalAlignment.Center, 8f) { looks.Fact is null ? null : new SoundButton(Preview.Sound).Id(PlayId), fact },
                note,
            };
        }

        // A model's picture always has the same shape, and room is kept for a texture that's still being read.
        float shape = Item.Kind == FileKind.Model ? (float)ModelPreview.Height / ModelPreview.Width
            : looks.Picture is { } picture ? MathF.Min((float)picture.Height / picture.Width, Tallest)
            : 1f;
        return new VStack(HorizontalAlignment.Leading, 8f)
        {
            note ?? FilePicture.Of(looks, Environment.Theme.Colors).Frame(width: Width, height: Width * shape).CornerRadius(Environment.Theme.RadiusSmall).Id(PictureId),
            fact,
        };
    }
}

/// <summary>
/// The selected file's preview large, in a window over everything between the title bar and the status bar, with the rest
/// dimmed. As with the settings window, there's nothing in it for the mouse to touch while it's closed, and a click beside
/// the window closes it.
/// </summary>
public sealed record LargePreview(FilePreview Preview) : UiView
{
    public const string WindowId = "large-preview";
    public const string ScrimId = "large-scrim";
    public const string CloseId = "large-close";
    public const string TitleId = "large-title";
    public const string PictureId = "large-picture";
    public const string PlayId = "large-play";
    public const string NoteId = "large-note";

    /// <summary>How near the window comes to the edges when there's too little room for all of it, and the room inside it.</summary>
    private const float Margin = 16f;
    private const float HeaderHeight = 40f;
    private const float GlyphSize = 128f;

    protected override UiView Build()
    {
        var item = Use(() => Preview.Enlarged);
        return new ZStack
        {
            item is null ? null : new Rectangle().Fill(Environment.Theme.Colors.Scrim).OnClick(Preview.Close).Id(ScrimId),
            item is null ? null : Window(item).Padding(Margin),
        }
        .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity);
    }

    private UiView Window(ContentItem item)
    {
        var looks = Use(() => Preview.Look(item));
        var theme = Environment.Theme;
        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            new HStack(VerticalAlignment.Center, 10f)
            {
                new Text(item.Name).FontSize(13f).Weight(FontWeight.SemiBold).LineLimit(1).Id(TitleId),
                looks.Fact is { } fact ? EditorLook.Note(fact).LineLimit(1) : null,
                new Spacer(),
                new Button("", Preview.Close) { Style = ButtonStyle.Ghost, Icon = IconName.Close }.Id(CloseId),
            }
            .Padding(0f, 7f, 0f, 16f)
            .Frame(height: HeaderHeight, maxWidth: UiExtensions.Infinity),
            new Divider(),
            Content(item, looks)
                .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.Center)
                .Padding(Margin),
        }
        .Stretched()
        .Padding(1f)
        .Background(theme.Colors.Raised)
        .Border(1f, theme.Colors.Border)
        .CornerRadius(theme.RadiusLarge)
        .Shadow(theme.Shadows.Large)
        .Id(WindowId)
        .Frame(maxWidth: SettingsWindow.Width, maxHeight: SettingsWindow.Height)
        .SmallControls(theme, height: 26f, fontSize: 13f);
    }

    private UiView Content(ContentItem item, FileLooks looks)
    {
        var note = looks.Note is { } why ? EditorLook.Note(why, 13f).Id(NoteId) : null;
        return item.Kind == FileKind.Sound
            ? new VStack(HorizontalAlignment.Center, 20f)
            {
                FileLook.Glyph(FileKind.Sound, GlyphSize),
                looks.Fact is null ? null : new SoundButton(Preview.Sound).Id(PlayId),
                note,
            }
            : note ?? FilePicture.Of(looks, Environment.Theme.Colors).Id(PictureId);
    }
}

/// <summary>Plays the selected sound, and stops it while it plays.</summary>
internal sealed record SoundButton(FilePreviewSound Sound) : UiView
{
    protected override UiView Build()
    {
        bool playing = Use(() => Sound.Playing);
        var colors = Environment.Theme.Colors;
        string label = playing ? "Stop" : "Play";
        return EditorLook.Clickable(
            look => new HStack(VerticalAlignment.Center, 7f)
            {
                EditorIcons.View(playing ? EditorIcon.Stop : EditorIcon.Play, 12f, colors.Foreground),
                new Text(label).FontSize(13f).Foreground(colors.Foreground),
            }
            .Padding(12f, 0f)
            .Frame(height: 26f)
            .Background(look.Hovered ? colors.Hover : colors.Secondary)
            .CornerRadius(Environment.Theme.RadiusSmall),
            Sound.Toggle)
        .Semantics(UiRole.Button, label);
    }
}

/// <summary>Draws a file's picture as big as fits the room it's given, in its own shape.</summary>
internal static class FilePicture
{
    /// <summary>How big the squares are that show behind the see-through parts of a picture.</summary>
    private const float Square = 8f;

    /// <summary>The picture, or nothing while there's none yet.</summary>
    public static UiView Of(FileLooks looks, ThemeColors colors) => new Canvas(draw =>
    {
        if (looks.Picture is not { } picture)
        {
            return;
        }

        var room = draw.Size;
        float scale = MathF.Min(room.Width / picture.Width, room.Height / picture.Height);
        float width = picture.Width * scale;
        float height = picture.Height * scale;
        var place = new UiRect((room.Width - width) / 2f, (room.Height - height) / 2f, width, height);
        if (looks.SeeThrough)
        {
            Checker(draw, place, colors);
        }

        draw.Image(picture, place);
    });

    /// <summary>Quiet squares in two greys, which are seen where the picture isn't.</summary>
    private static void Checker(CanvasDrawing draw, UiRect place, ThemeColors colors)
    {
        draw.Rectangle(place, colors.Background);
        var other = colors.Background.Mix(colors.Foreground, 0.12f);
        for (int row = 0; row * Square < place.Height; row++)
        {
            for (int column = row % 2; column * Square < place.Width; column += 2)
            {
                float x = column * Square;
                float y = row * Square;
                draw.Rectangle(new UiRect(place.X + x, place.Y + y, MathF.Min(Square, place.Width - x), MathF.Min(Square, place.Height - y)), other);
            }
        }
    }
}
