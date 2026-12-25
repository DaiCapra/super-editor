using Super.Ui;

namespace SuperEditor.Logging;

/// <summary>The log along the bottom of the window: its lines, with the button that empties it over them.</summary>
public sealed record LogPanel(EditorLog Log, EditorPanels Panels) : UiView
{
    public const string PanelId = "log";
    public const string ClearId = "log-clear";
    public const string CloseId = "log-close";

    public const float HeaderHeight = 28f;

    protected override UiView Build() => EditorLook.BottomPanel(
        Use(() => Panels.LogOpen),
        PanelId,
        "Log",
        new LogButton(ClearId, "Clear", "Empty the log", Log.Clear, new Text("Clear").FontSize(12f).Padding(8f, 0f)),
        () => Panels.ShowLog(false),
        new LogList(Log),
        Environment.Theme.Colors);
}
