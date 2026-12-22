using Super;
using Super.Ui;
using SuperEditor.Play;

namespace SuperEditor.SceneView;

/// <summary>
/// The scene view in the window: the picture of the open scene, with the scene's name over one corner and, over
/// another, what's wrong with its files and what stopped the game from playing. None of it takes the mouse, which
/// <see cref="SceneViewport"/> reads for the camera and for picking.
/// </summary>
public sealed record SceneViewPane(SceneViewport Viewport, SceneSession Session, GamePlay Play) : UiView
{
    /// <summary>What shows before there's a picture, near the colour the picture's own sky has.</summary>
    private static readonly Color Backdrop = Color.Hex("#1B1C1F");

    /// <summary>How many problems are listed before the rest are only counted.</summary>
    private const int ProblemsShown = 4;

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

        if (name is null)
        {
            view = view.Overlay(Session.Folder is { } folder
                ? Empty("This project has no scenes yet.", $"A scene is a JSON file in {folder.Root}.", colors)
                : Empty("No scene is open.", "Start the editor with a project's folder or a scene file.", colors));
        }
        else
        {
            view = view.Overlay(Title(name, colors), Alignment.TopLeading);
        }

        // The scene's own come first: a build's can be many, and they're only there after a Play that failed.
        string[] problems = [.. Session.Problems, .. Play.Problems];
        if (problems.Length > 0)
        {
            view = view.Overlay(Problems(problems, colors), Alignment.BottomLeading);
        }

        return view.IgnoresPointer().Id("scene-view");
    }

    /// <summary>The scene's name, and a badge that says the view shows the file and not a running game.</summary>
    private static UiView Title(string name, ThemeColors colors) => new HStack(VerticalAlignment.Center, 8f)
    {
        new Text("Scene").FontSize(11f).Weight(FontWeight.SemiBold).Foreground(colors.Foreground)
            .Padding(2f, 7f)
            .Background(Color.Hex("#2B4C7E"))
            .CornerRadius(4f)
            .Id("scene-badge"),
        new Text(name).FontSize(13f).Foreground(colors.Foreground).Id("scene-name"),
    }
    .Padding(5f, 10f, 5f, 6f)
    .Background(colors.Surface with { A = 0.85f })
    .CornerRadius(6f)
    .Padding(10f);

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
