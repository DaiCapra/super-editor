using Super.Ui;
using SuperEditor.Records;

namespace SuperEditor;

/// <summary>The titles over the window's left side, which choose what it shows: the open scene's hierarchy or the project's records.</summary>
public sealed record SideTabs(RecordSession Records) : UiView
{
    public const string HierarchyId = "show-hierarchy";
    public const string RecordsId = "show-records";

    protected override UiView Build()
    {
        bool records = Use(() => Records.Showing);
        return new HStack(VerticalAlignment.Center, 12f)
        {
            Tab("Hierarchy", !records, () => Records.Show(false)).Id(HierarchyId),
            Tab("Records", records, () => Records.Show(true)).Id(RecordsId),
        }
        .LayoutPriority(1f);
    }

    private UiView Tab(string title, bool shown, Action show)
    {
        var colors = Environment.Theme.Colors;
        return new Pressable(
            look => new Text(title)
                .FontSize(12f)
                .Weight(FontWeight.SemiBold)
                .Foreground(shown || look.Hovered ? colors.Foreground : colors.MutedForeground)
                .LineLimit(1)
                .Frame(minHeight: 24f)
                .Overlay(new Rectangle().Fill(shown ? colors.Primary : default).Frame(height: 2f), Alignment.Bottom),
            show)
        {
            Focusable = false,
        }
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
