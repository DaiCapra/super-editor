using Super.Ui;
using SuperEditor.Docking;
using SuperEditor.Settings;

namespace SuperEditor.Logging;

/// <summary>The log: its lines, as many as the panel has room for.</summary>
public sealed record LogPanel(EditorLog Log, EditorPanels Panels, LogSelection Selection, EditorSettings Settings) : UiView
{
    public const string PanelId = "log";
    public const string ClearId = "log-clear";
    public const string CloseId = "log-close";

    public const float HeaderHeight = 28f;

    protected override UiView Build()
    {
        float height = Use(() => Panels.InsideOf(EditorPanel.Log)?.Height ?? 0f);
        return EditorLook.Panel(new LogList(Log, Selection, height, Settings), Environment.Theme.Colors).Id(PanelId);
    }
}

/// <summary>The button that empties the log, at the end of the line with its tab.</summary>
internal sealed record ClearLog(EditorLog Log) : UiView
{
    protected override UiView Build() =>
        new LogButton(LogPanel.ClearId, "Clear", "Clear the log", Log.Clear, new Text("Clear").FontSize(12f).Padding(8f, 0f));
}
