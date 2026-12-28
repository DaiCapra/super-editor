using Super;
using Super.Ui;
using SuperEditor.Icons;
using SuperEditor.Keyboard;
using SuperEditor.SceneView;
using SuperEditor.Settings;

namespace SuperEditor.Play;

/// <summary>
/// What the Game tab has in the interface: what the game is doing, and a button that starts it. The game's own window
/// covers it while the game plays there.
/// </summary>
public sealed record GameViewPane(GameView View, EditorSettings Settings) : UiView
{
    public const string PaneId = "game-view";
    public const string NoteId = "game-note";
    public const string StartId = "game-start";

    /// <summary>The colour behind the game, which the game's place has too, so nothing flashes as its window opens.</summary>
    public static readonly Color Backdrop = Color.Hex("#0D0E10");

    protected override UiView Build()
    {
        var play = View.Play;
        Use(() => play.Revision);
        string note = Use(() => View.Note);
        bool starts = Use(() => play.State == PlayState.Stopped && play.CanPlay);
        string? keys = Use(() => Shortcuts.Play.In(Settings))?.ToString();
        var colors = Environment.Theme.Colors;
        var middle = new VStack(HorizontalAlignment.Center, 12f)
        {
            new Text(note).FontSize(14f).Foreground(colors.MutedForeground).Id(NoteId),
            starts ? Start(play, keys, colors) : null,
        };
        UiView view = new Rectangle().Fill(Backdrop).Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity)
            .Overlay(middle.Padding(20f));
        if (play.Problems.Count > 0)
        {
            view = view.Overlay(SceneViewPane.Problems([.. play.Problems], colors), Alignment.BottomLeading);
        }

        return view.Id(PaneId);
    }

    private static UiView Start(GamePlay play, string? keys, ThemeColors colors) => EditorLook.Clickable(
        look => new HStack(VerticalAlignment.Center, 8f)
        {
            EditorIcons.View(EditorIcon.Play, 12f, PlayControls.GreenInk),
            new Text("Play").FontSize(13f).Weight(FontWeight.SemiBold).Foreground(colors.Foreground),
        }
        .Padding(14f, 7f)
        .Background(look.Hovered ? colors.Hover : colors.Surface)
        .Border(1f, colors.Border)
        .CornerRadius(5f),
        play.Play)
        .Semantics(UiRole.Button, "Play")
        .Tooltip(EditorLook.Tip("Play the game", colors, keys: keys))
        .Id(StartId);
}
