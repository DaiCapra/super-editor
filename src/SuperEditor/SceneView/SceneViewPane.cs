using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Play;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// The scene view in the window: the picture of the open scene or of the running game, with the toolbar over one corner and, over another,
/// what's wrong with its files and what stopped the game from playing. Only the toolbar takes the mouse, which
/// <see cref="SceneControls"/> reads everywhere else for the camera and for picking. The tabs of the open scenes are over all of it.
/// </summary>
/// <param name="ShowScene">Has the window show the open scene, in place of the running game.</param>
public sealed record SceneViewPane(SceneViewport Viewport, SceneSession Session, GamePlay Play, SceneToolContext Tools, Action ShowScene, SceneDrop Drop) : UiView
{
    /// <summary>What shows before there's a picture, near the colour the picture's own sky has.</summary>
    private static readonly Color Backdrop = Color.Hex("#1B1C1F");

    /// <summary>How many problems are listed before the rest are only counted.</summary>
    private const int ProblemsShown = 4;

    /// <summary>The line round the box a drag selects by: the accent colour, light enough to show on a dark scene.</summary>
    private static readonly Color BoxLine = Color.Hex("#7FB0FF");

    /// <summary>The id of the box a drag selects by, while one is dragged.</summary>
    public const string BoxId = "scene-box";

    /// <summary>The id of the fly speed, which shows for a moment when the wheel changes it.</summary>
    public const string FlySpeedId = "scene-fly-speed";

    /// <summary>The id of the note that says where a change to the place of the selected entity goes, while the running game shows.</summary>
    public const string PlaceId = "scene-place";

    protected override UiView Build()
    {
        Use(() => Viewport.Pictures);
        var pane = Use(() => Viewport.Pane);
        Use(() => Session.Revision);
        Use(() => Play.Revision);
        string? name = Use(() => Session.Name);
        var colors = Environment.Theme.Colors;

        UiView view = new Rectangle().Fill(Backdrop).Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity);
        if (Viewport.Image is { } image && pane is { Width: > 0f, Height: > 0f })
        {
            view = view.Overlay(new Image(image).Frame(width: pane.Width, height: pane.Height), Alignment.TopLeading);
        }

        if (Use(() => Viewport.Box) is { } box)
        {
            var corner = Vector2.Min(box.From, box.To);
            var size = Vector2.Max(box.From, box.To) - corner;
            view = view.Overlay(
                new Rectangle().Fill(BoxLine with { A = 0.15f }).Frame(width: size.X, height: size.Y).Border(1f, BoxLine)
                    .Offset(corner.X, corner.Y).Id(BoxId),
                Alignment.TopLeading);
        }

        if (Use(() => Viewport.FlySpeedShown) is { } speed)
        {
            view = view.Overlay(new Text(speed).FontSize(20f).Foreground(colors.Foreground)
                .Padding(8f, 14f).Background(colors.Surface with { A = 0.85f }).CornerRadius(6f).Id(FlySpeedId));
        }

        bool live = Use(() => Tools.Sources.Live is not null);
        bool flings = Use(() => Tools.Sources.Live is { CanFling: true });
        if (Use(() => Tools.Sources.Live?.Goes) is { } place)
        {
            string note = flings ? $"{place.Note} Hold Shift as you let go to fling it." : place.Note;

            // Under the toolbar, where the eye is before a drag begins.
            view = view.Overlay(new Text(note).FontSize(12f).Foreground(place.Saved ? colors.Foreground : colors.Warning).LineLimit(2)
                .Padding(4f, 8f).Background(colors.Surface with { A = 0.85f }).CornerRadius(6f).Id(PlaceId)
                .Padding(SceneToolbar.Height + 4f, 10f, 0f, 10f), Alignment.TopLeading);
        }

        view = (name, Session.Folder) switch
        {
            _ when live => view,
            ({ } open, _) => view,
            (_, not null) when Session.Names.Count > 0 => view.Overlay(Empty("No scene open.", "Double-click one in Files to open it.", colors)),
            (_, { } folder) => view.Overlay(Empty("No scenes.", $"A scene is a {SceneFolder.Extension} file in {folder.Root}.", colors)),
            _ => view.Overlay(Empty("No scene open.", "Start the editor with a project or a scene.", colors)),
        };

        // The scene's own come first: a build's can be many, and they're only there after a Play that failed.
        string[] problems = [.. Session.Problems, .. Play.Problems];
        if (problems.Length > 0)
        {
            view = view.Overlay(Problems(problems, colors), Alignment.BottomLeading);
        }

        // The toolbar goes over what lets the mouse through, so it alone is clicked.
        view = view.IgnoresPointer();
        if (name is not null || live)
        {
            view = view.Overlay(new SceneToolbar(Tools), Alignment.TopLeading);
        }

        if (Use(() => Drop.Waits))
        {
            view = view.Overlay(Drop.View(colors));
        }

        view = view.Id("scene-view");
        return Use(() => Session.Tabs.Count) == 0 ? view : new VStack(HorizontalAlignment.Leading, 0f) { new SceneTabs(Session, ShowScene), view }.Stretched();
    }

    private static UiView Empty(string what, string next, ThemeColors colors) => new VStack(HorizontalAlignment.Center, 6f)
    {
        new Text(what).FontSize(15f).Foreground(colors.Foreground),
        new Text(next).FontSize(13f).Foreground(colors.MutedForeground),
    }
    .Padding(14f, 18f)
    .Background(colors.Surface with { A = 0.85f })
    .CornerRadius(6f)
    .Id("scene-empty");

    /// <summary>A list of what's wrong, for a corner of a view.</summary>
    internal static UiView Problems(string[] problems, ThemeColors colors)
    {
        var list = new VStack(HorizontalAlignment.Leading, 3f);
        foreach (string problem in problems.Take(ProblemsShown))
        {
            list.Add(new Text(problem).FontSize(12f).Foreground(colors.Foreground).LineLimit(2));
        }

        if (problems.Length > ProblemsShown)
        {
            list.Add(new Text($"and {problems.Length - ProblemsShown} more").FontSize(12f).Foreground(colors.MutedForeground));
        }

        return list
            .Padding(8f, 10f)
            .Background(colors.Surface with { A = 0.92f })
            .Border(1f, colors.Warning with { A = 0.7f })
            .CornerRadius(6f)
            .Padding(10f)
            .Id("scene-problems");
    }
}
