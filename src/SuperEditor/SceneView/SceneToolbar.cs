using Super;
using Super.Ui;

namespace SuperEditor.SceneView;

/// <summary>
/// The bar over the top left corner of the scene view: a badge that says whether the view shows the file or the running
/// game, and the tools of <see cref="SceneTools"/>, with a line between two groups of them. While a game runs, a click on the badge goes from one to the other. The scene's name is in the
/// title bar. Unlike the rest of what's over the view, it takes the mouse.
/// </summary>
internal sealed record SceneToolbar(SceneToolContext Context) : UiView
{
    /// <summary>How wide and tall a tool's button is, and how tall the bar is inside its edge.</summary>
    public const float ButtonSize = 24f;

    /// <summary>How far down the scene view the bar reaches: a button, and the edges round it.</summary>
    public const float Height = ButtonSize + 28f;

    /// <summary>How wide and tall the icon on a button is.</summary>
    public const float IconSize = 16f;

    /// <summary>The badge's colour for the running game, which is far from the blue that everything of the editor has.</summary>
    private static readonly Color Live = Color.Hex("#B4441F");

    protected override UiView Build()
    {
        bool live = Use(() => Context.Sources.Live is not null);
        var colors = Environment.Theme.Colors;
        bool canSwitch = Use(() => Context.Sources.HasGame);
        var bar = new HStack(VerticalAlignment.Center, 2f)
        {
            (canSwitch
                ? EditorLook.Clickable(_ => Badge(live, colors), Context.Sources.Switch)
                    .Semantics(UiRole.Button, live ? "Live" : "Scene")
                    .Tooltip(EditorLook.Tip(live ? "Show the scene" : "Show the running game", colors))
                : Badge(live, colors))
                .Id("scene-badge")
                .Padding(0f, 6f, 0f, 2f),
        };
        foreach (var group in SceneTools.Groups)
        {
            bar.Add(new Rectangle().Fill(colors.MutedForeground with { A = 0.35f })
                .Frame(width: 1f, height: ButtonSize - 8f)
                .Padding(0f, 4f));
            foreach (var tool in group)
            {
                bar.Add(tool.View(Context));
            }
        }

        return bar
            .Padding(4f)
            .Background(colors.Surface with { A = 0.85f })
            .CornerRadius(6f)
            .Id("scene-toolbar")
            .Padding(10f);
    }

    private static UiView Badge(bool live, ThemeColors colors) => new Text(live ? "Live" : "Scene").FontSize(11f).Weight(FontWeight.SemiBold).Foreground(colors.Foreground)
        .Padding(2f, 7f)
        .Background(live ? Live : EditorLook.Accent)
        .CornerRadius(4f);
}
