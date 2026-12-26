using Super.Ui;
using SuperEditor.Live;
using SuperEditor.Records;

namespace SuperEditor;

/// <summary>
/// The titles over the window's left side, which choose what it shows: the open scene's hierarchy, the project's records,
/// or the entities of the game while one plays that can be looked into.
/// </summary>
public sealed record SideTabs(RecordSession Records, LiveView Live) : UiView
{
    public const string HierarchyId = "show-hierarchy";
    public const string RecordsId = "show-records";
    public const string GameId = "show-game";

    protected override UiView Build()
    {
        bool records = Use(() => Records.Showing);
        bool game = Use(() => Live.Showing);
        bool linked = Use(() => Live.Game.Linked);
        return new HStack(VerticalAlignment.Center, 12f)
        {
            Tab("Hierarchy", !records && !game, () => Show(records: false)).Id(HierarchyId),
            Tab("Records", records, () => Show(records: true)).Id(RecordsId),
            linked || game ? Tab("Game", game, () => Live.Show(true)).Id(GameId) : null,
        }
        .LayoutPriority(1f);
    }

    private void Show(bool records)
    {
        Live.Show(false);
        Records.Show(records);
    }

    private UiView Tab(string title, bool shown, Action show)
    {
        var colors = Environment.Theme.Colors;
        return EditorLook.Clickable(
            look => new Text(title)
                .FontSize(12f)
                .Weight(FontWeight.SemiBold)
                .Foreground(shown || look.Hovered ? colors.Foreground : colors.MutedForeground)
                .LineLimit(1)
                .Frame(minHeight: 24f)
                .Overlay(new Rectangle().Fill(shown ? colors.Primary : default).Frame(height: 2f), Alignment.Bottom),
            show)
            .Semantics(UiRole.Tab, title, isChecked: shown);
    }
}

/// <summary>One part of the window, such as its left side: what it has for the records while those show, and what it has for the open scene otherwise.</summary>
internal sealed record SidePanel(RecordSession Records, UiView ForRecords, UiView ForScene) : UiView
{
    protected override UiView Build()
    {
        bool records = Use(() => Records.Showing);
        return (records ? ForRecords : ForScene).Id(records);
    }
}

/// <summary>A part of the window that has something else in it while the running game shows in place of the open scene.</summary>
internal sealed record LivePart(LiveView Live, UiView ForGame, UiView ForScene) : UiView
{
    protected override UiView Build()
    {
        bool game = Use(() => Live.Showing);
        return (game ? ForGame : ForScene).Id(game);
    }
}
