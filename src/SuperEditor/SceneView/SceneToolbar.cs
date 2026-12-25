using Super;
using Super.Ui;

namespace SuperEditor.SceneView;

/// <summary>
/// The bar over the top left corner of the scene view: a badge that says the view shows the file and not a running
/// game, the scene's name, and the tools of <see cref="SceneTools"/>, with a line between two groups of them. Unlike
/// the rest of what's over the view, it takes the mouse.
/// </summary>
internal sealed record SceneToolbar(string Scene, SceneToolContext Context) : UiView
{
    /// <summary>How wide and tall a tool's button is, and how tall the bar is inside its edge.</summary>
    public const float ButtonSize = 24f;

    /// <summary>How wide and tall the drawing on a button is.</summary>
    public const float GlyphSize = 14f;

    public const string Id = "scene-toolbar";

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        var bar = new HStack(VerticalAlignment.Center, 2f)
        {
            new HStack(VerticalAlignment.Center, 8f)
            {
                new Text("Scene").FontSize(11f).Weight(FontWeight.SemiBold).Foreground(colors.Foreground)
                    .Padding(2f, 7f)
                    .Background(EditorLook.Accent)
                    .CornerRadius(4f)
                    .Id("scene-badge"),
                new Text(Scene).FontSize(13f).Foreground(colors.Foreground).Id("scene-name"),
            }
            .Padding(0f, 6f, 0f, 2f),
        };
        foreach (var group in SceneTools.Groups)
        {
            bar.Add(new Rectangle().Fill(colors.MutedForeground with { A = 0.35f }).Frame(width: 1f, height: ButtonSize - 8f).Padding(0f, 4f));
            foreach (var tool in group)
            {
                bar.Add(tool.View(Context));
            }
        }

        return bar
            .Padding(4f)
            .Background(colors.Surface with { A = 0.85f })
            .CornerRadius(6f)
            .Id(Id)
            .Padding(10f);
    }
}
