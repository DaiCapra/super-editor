using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Checking;
using SuperEditor.Docking;
using SuperEditor.Logging;
using SuperEditor.Records;
using SuperEditor.Tasks;

namespace SuperEditor;

/// <summary>
/// The thin bar along the window's bottom edge: on the left the toggles that show the log and the problems, and the last
/// thing the editor or a command said, on the right what's selected and what the editor does in the background, and in the corner a grip that resizes the window.
/// <see cref="WindowFrame"/> makes the grip work, as it makes the title bar move the window.
/// </summary>
public sealed record StatusBar(SceneSession Session, RecordSession Records, ContentBrowser Files, WindowFrame Window, EditorLog Log, EditorPanels Panels, ContentCheck Check, BackgroundTasks Tasks) : UiView
{
    public const float Height = 24f;

    /// <summary>How wide the grip's place at the end of the bar is. It's as tall as the bar.</summary>
    public const float GripWidth = 22f;

    private const float GripGlyph = 10f;

    /// <summary>
    /// Whether a point, in interface units from the top left corner of a window of this size, is on the grip. Windows
    /// asks before the interface sees the mouse, so this works from the sizes above and not from the views.
    /// </summary>
    public static bool IsGrip(float x, float y, float width, float height) =>
        x >= width - GripWidth && x < width && y >= height - Height && y < height;

    protected override UiView Build()
    {
        var said = Use(() => Log.Said);
        string? about = Use(About);
        bool maximized = Use(() => Window.Maximized);
        var colors = Environment.Theme.Colors;
        return new HStack(VerticalAlignment.Center, 12f)
        {
            new HStack(VerticalAlignment.Center, 0f) { new LogToggle(Log, Panels), new ProblemsToggle(Check, Panels) },
            new Text(said?.OneLine ?? "")
                .FontSize(12f)
                .Foreground(said is { Problem: true } ? colors.Warning : colors.MutedForeground)
                .LineLimit(1)
                .Id("status"),
            new Spacer(),
            about is null ? null : EditorLook.Note(about).LineLimit(1).Id("status-selection"),
            new TasksToggle(Tasks, Panels),
            new PanelsMenu(Panels),

            // A maximized window can't be resized, and elsewhere the system's own frame has its own grips.
            WindowFrame.IsSupported && !maximized
                ? new Canvas(draw => DrawGrip(draw, colors.MutedForeground with { A = 0.75f }))
                    .Frame(GripGlyph, GripGlyph)
                    .Frame(GripWidth, Height)
                    .Semantics(UiRole.Button, "Resize the window")
                    .Id("resize-grip")
                : new Spacer().Frame(width: 10f),
        }
        .Frame(height: Height, maxWidth: UiExtensions.Infinity)
        .Background(colors.Surface)
        .Id("status-bar");
    }

    /// <summary>What's selected, the folder that's open while no file in it is, or how many entities the open scene has while none of them is.</summary>
    private string? About() => Panels.Subject == PropertiesOf.File
        ? ContentFolder.InProject(Files.Selected ?? Files.Folder)
        : Panels.Subject == PropertiesOf.Record ? Records.Group.Count > 1 ? $"{Records.Group.Count} records in {Records.Catalog}" : Records.Open?.Record.Name
        : Session.Selection.Count > 1 ? $"{Session.Selection.Count} entities selected"
        : Session.Selected ?? Session.Scene?.All.Count switch { null => null, 1 => "1 entity", int count => $"{count} entities" };

    /// <summary>Three slanted lines that grow towards the corner, as a window's grip has always looked.</summary>
    private static void DrawGrip(CanvasDrawing draw, Color ink)
    {
        const float edge = GripGlyph - 0.5f;
        foreach (float start in (ReadOnlySpan<float>)[1f, 4.5f, 8f])
        {
            draw.Line(new Vector2(edge, start), new Vector2(start, edge), ink, 1.1f);
        }
    }
}
