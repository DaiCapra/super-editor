using Super.Ui;

namespace SuperEditor.Logging;

/// <summary>
/// A small button of the log's, in its header and in the status bar: quiet until it's pointed at, with a tooltip.
/// </summary>
/// <param name="Name">What the button is called, for whoever reads the interface by meaning.</param>
/// <param name="Face">What it shows. Its text and icons take the button's colour.</param>
internal sealed record LogButton(string ButtonId, string Name, string Tip, Action Click, UiView Face, float Height) : UiView
{
    /// <summary>Whether what the button turns on is on, or null for one that turns nothing on. It's lit while it is.</summary>
    public bool? On { get; init; }

    /// <summary>What there is to know about it beyond its name, or null for nothing.</summary>
    public string? Note { get; init; }

    /// <summary>How round its corners are.</summary>
    public float Radius { get; init; } = 3f;

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        return new Pressable(look =>
        {
            bool lit = look.Hovered || On == true;
            return Face
                .Foreground(lit ? colors.Foreground : colors.MutedForeground)
                .Frame(height: Height)
                .Background(look.Pressed ? EditorLook.Pressed(colors.Hover, colors) : lit ? colors.Hover : default)
                .CornerRadius(Radius);
        }, Click)
        {
            Focusable = false,
        }
        .Semantics(UiRole.Button, Name, Note, On)
        .Tooltip(EditorLook.Tip(Tip, colors))
        .Id(ButtonId);
    }
}
