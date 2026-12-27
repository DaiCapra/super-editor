using Super.Ui;

namespace SuperEditor.Docking;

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

/// <summary>
/// A panel in two parts beside each other: a list to choose from, and what was chosen. A panel too narrow for both has
/// only one of them.
/// </summary>
public sealed record PanelPair(EditorPanels Panels, EditorPanel Panel, UiView List, UiView Chosen) : UiView
{
    /// <summary>How wide the list is, with room for the line beside it.</summary>
    public const float ListWidth = 220f;

    /// <summary>The narrowest a panel is that has both.</summary>
    private const float Both = 520f;

    /// <summary>Whether the list is what a narrow panel has.</summary>
    public bool KeepsList { get; init; }

    /// <summary>How wide what was chosen is.</summary>
    public static float ChosenWidth(EditorPanels panels, EditorPanel panel) =>
        panels.InsideOf(panel) is { } inside ? inside.Width >= Both ? inside.Width - ListWidth - EditorLayout.Line : inside.Width : 0f;

    protected override UiView Build()
    {
        bool both = Use(() => Panels.InsideOf(Panel) is { Width: >= Both });
        return new HStack(VerticalAlignment.Top, 0f)
        {
            both || KeepsList ? List.Frame(width: both ? ListWidth : null, maxWidth: both ? null : UiExtensions.Infinity, maxHeight: UiExtensions.Infinity).Id("list") : null,
            both ? new Divider() : null,
            both || !KeepsList ? Chosen.Stretched().Id("chosen") : null,
        }
        .Stretched();
    }
}

/// <summary>The menu that shows and puts away every panel, and puts them all back in their places.</summary>
public sealed record PanelsMenu(EditorPanels Panels) : UiView
{
    public const string MenuId = "panels";
    public const string Reset = "Reset the layout";

    protected override UiView Build()
    {
        Use(() => Panels.Revision);
        bool live = Use(() => Panels.HasLive);
        var items = Enum.GetValues<EditorPanel>()
            .Where(panel => live || panel != EditorPanel.Live)
            .Select(panel => new MenuItem(panel.ToString(), () => Toggle(panel)) { Checked = Panels.IsVisible(panel) });
        return new Menu("Panels", [.. items, MenuItem.Divider, new MenuItem(Reset, Panels.Reset)])
            .SmallControls(Environment.Theme, height: 20f, fontSize: 12f)
            .Id(MenuId);
    }

    private void Toggle(EditorPanel panel)
    {
        if (Panels.IsVisible(panel))
        {
            Panels.Close(panel);
        }
        else
        {
            Panels.Show(panel);
        }
    }
}
