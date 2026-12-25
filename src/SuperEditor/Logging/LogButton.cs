using Super.Ui;

namespace SuperEditor.Logging;

/// <summary>
/// A small button of the log's or the problems', quiet until it's pointed at, with a tooltip. One that turns something on
/// is in the status bar and as tall as that, and any other is in a header.
/// </summary>
/// <param name="Name">What the button is called, for whoever reads the interface by meaning.</param>
/// <param name="Face">What it shows. Its text and icons take the button's colour.</param>
internal sealed record LogButton(string ButtonId, string Name, string Tip, Action Click, UiView Face) : UiView
{
    /// <summary>Whether what the button turns on is on, or null for one that turns nothing on. It's lit while it is.</summary>
    public bool? On { get; init; }

    /// <summary>What there is to know about it beyond its name, or null for nothing.</summary>
    public string? Note { get; init; }

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        return EditorLook.Clickable(look =>
        {
            bool lit = look.Hovered || On == true;
            return Face
                .Foreground(lit ? colors.Foreground : colors.MutedForeground)
                .Frame(height: On is null ? 20f : StatusBar.Height)
                .Background(look.Pressed ? EditorLook.Pressed(colors.Hover, colors) : lit ? colors.Hover : default)
                .CornerRadius(On is null ? 3f : 0f);
        }, Click)
        .Semantics(UiRole.Button, Name, Note, On)
        .Tooltip(EditorLook.Tip(Tip, colors))
        .Id(ButtonId);
    }
}
