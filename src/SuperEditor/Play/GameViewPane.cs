using Super;
using Super.Ui;
using SuperEditor.SceneView;
using SuperEditor.Tasks;

namespace SuperEditor.Play;

/// <summary>
/// What the Game tab has in the interface: a ring that turns until the game shows. The game's own window covers it while
/// the game plays there. What the game is doing meanwhile is in the log.
/// </summary>
public sealed record GameViewPane(GameView View) : UiView
{
    public const string DockedId = "game-view";
    public const string BorderlessId = "game-view-borderless";
    public const string NoteId = "game-note";
    public const string RingId = "game-ring";

    private const float RingSize = 28f;

    /// <summary>The colour behind the game, which the game's place has too, so nothing flashes as its window opens.</summary>
    public static readonly Color Backdrop = Color.Hex("#0D0E10");

    public string PaneId { get; init; } = DockedId;

    protected override UiView Build()
    {
        var play = View.Play;
        Use(() => play.Revision);
        string note = Use(() => View.Note);
        bool waits = Use(() => View.Waits);
        var colors = Environment.Theme.Colors;
        UiView view = new Rectangle().Fill(Backdrop).Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity);
        if (waits)
        {
            view = view.Overlay(new TurningRing(RingSize).Id(RingId));
        }
        else if (note.Length > 0)
        {
            view = view.Overlay(new Text(note).FontSize(14f).Foreground(colors.MutedForeground).Id(NoteId).Padding(20f));
        }

        if (play.Problems.Count > 0)
        {
            view = view.Overlay(SceneViewPane.Problems([.. play.Problems], colors), Alignment.BottomLeading);
        }

        return view.Id(PaneId);
    }
}
