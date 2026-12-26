using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Play;

namespace SuperEditor.SceneView;

/// <summary>
/// The scene view in the window: the picture of the open scene, with the toolbar over one corner and, over another,
/// what's wrong with its files and what stopped the game from playing. Only the toolbar takes the mouse, which
/// <see cref="SceneControls"/> reads everywhere else for the camera and for picking.
/// </summary>
public sealed record SceneViewPane(SceneViewport Viewport, SceneSession Session, GamePlay Play, SceneToolContext Tools) : UiView
{
    /// <summary>What shows before there's a picture, near the colour the picture's own sky has.</summary>
    private static readonly Color Backdrop = Color.Hex("#1B1C1F");

    /// <summary>How many problems are listed before the rest are only counted.</summary>
    private const int ProblemsShown = 4;

    /// <summary>The line round the box a drag selects by: the accent colour, light enough to show on a dark scene.</summary>
    private static readonly Color BoxLine = Color.Hex("#7FB0FF");

    /// <summary>The id of the box a drag selects by, while one is dragged.</summary>
    public const string BoxId = "scene-box";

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

        view = (name, Session.Folder) switch
        {
            ({ } open, _) => view,
            (_, { } folder) => view.Overlay(Empty("This project has no scenes yet.", $"A scene is a JSON file in {folder.Root}.", colors)),
            _ => view.Overlay(Empty("No scene is open.", "Start the editor with a project's folder or a scene file.", colors)),
        };

        // The scene's own come first: a build's can be many, and they're only there after a Play that failed.
        string[] problems = [.. Session.Problems, .. Play.Problems];
        if (problems.Length > 0)
        {
            view = view.Overlay(Problems(problems, colors), Alignment.BottomLeading);
        }

        // The toolbar goes over what lets the mouse through, so it alone is clicked.
        view = view.IgnoresPointer();
        if (name is not null)
        {
            view = view.Overlay(new SceneToolbar(Tools), Alignment.TopLeading);
        }

        return view.Id("scene-view");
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

    private static UiView Problems(string[] problems, ThemeColors colors)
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
