using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Live;
using SuperEditor.Records;

namespace SuperEditor;

/// <summary>
/// The titles over the window's left side, which choose what the window shows: the open scene's hierarchy, the project's
/// records, its files, or the entities of the game while one plays that can be looked into.
/// </summary>
public sealed record SideTabs(RecordSession Records, LiveView Live, ContentBrowser Files) : UiView
{
    public const string HierarchyId = "show-hierarchy";
    public const string RecordsId = "show-records";
    public const string FilesId = "show-files";
    public const string GameId = "show-game";

    protected override UiView Build()
    {
        bool records = Use(() => Records.Showing);
        bool game = Use(() => Live.Showing);
        bool files = Use(() => Files.Showing);
        bool linked = Use(() => Live.Game.Linked);
        return new HStack(VerticalAlignment.Center, 12f)
        {
            Tab("Hierarchy", !records && !files && !game, () => Show()).Id(HierarchyId),
            Tab("Records", records, () => Show(records: true)).Id(RecordsId),
            Tab("Files", files, () => Show(files: true)).Id(FilesId),
            linked || game ? Tab("Game", game, () => Show(live: true)).Id(GameId) : null,
        }
        .LayoutPriority(1f);
    }

    /// <summary>Shows one of these in place of whatever does now, or the open scene for none.</summary>
    internal void Show(bool records = false, bool files = false, bool live = false)
    {
        Records.Show(records);
        Files.Show(files);
        Live.Show(live);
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

/// <summary>One of two things in the same part of the window, which is another one as soon as what's asked for is.</summary>
/// <param name="First">Whether it's the first of the two now.</param>
internal sealed record EitherPart(Func<bool> First, UiView Then, UiView Otherwise) : UiView
{
    protected override UiView Build()
    {
        bool first = Use(First);
        return (first ? Then : Otherwise).Id(first);
    }
}
