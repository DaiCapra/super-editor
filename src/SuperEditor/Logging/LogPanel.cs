using Super.Ui;

namespace SuperEditor.Logging;

/// <summary>
/// The log along the bottom of the window, which takes no room while it's put away: a thin header with the buttons that
/// empty it and put it away, and the lines under that.
/// </summary>
public sealed record LogPanel(EditorLog Log, EditorPanels Panels) : UiView
{
    public const string PanelId = "log";
    public const string ClearId = "log-clear";
    public const string CloseId = "log-close";

    public const float HeaderHeight = 28f;

    private const float ButtonHeight = 20f;

    protected override UiView Build()
    {
        bool open = Use(() => Panels.LogOpen);
        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            open ? new Divider() : null,
            open ? Panel() : null,
        }
        .Frame(maxWidth: UiExtensions.Infinity);
    }

    private UiView Panel() => new VStack(HorizontalAlignment.Leading, 0f)
    {
        Header(),
        new Divider(),
        new LogList(Log),
    }
    .Frame(height: EditorLayout.LogHeight, maxWidth: UiExtensions.Infinity, alignment: Alignment.TopLeading)
    .Background(Environment.Theme.Colors.Surface)
    .Id(PanelId);

    private UiView Header() => new HStack(VerticalAlignment.Center, 4f)
    {
        EditorLook.Title("Log"),
        new Spacer(),
        new LogButton(ClearId, "Clear", "Empty the log", Log.Clear, new Text("Clear").FontSize(12f).Padding(8f, 0f), ButtonHeight),
        new LogButton(CloseId, "Close", "Put the log away", () => Panels.ShowLog(false), new Icon(IconName.Close).FontSize(12f).Frame(width: 24f), ButtonHeight),
    }
    .Padding(0f, 6f, 0f, 12f)
    .Frame(height: HeaderHeight, maxWidth: UiExtensions.Infinity);
}
