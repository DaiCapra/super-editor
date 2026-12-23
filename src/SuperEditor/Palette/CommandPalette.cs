using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Properties;

namespace SuperEditor.Palette;

/// <summary>
/// The command palette: a box to type in over a list of the commands that fit. It takes no room where it's put, and
/// opens as a popup under that place, over everything else in the window.
/// </summary>
/// <remarks>
/// It's one of Super's popups and not an overlay as the settings window is, because a popup takes the keyboard from
/// whatever had it, such as a field of the properties, and gives it back when it closes.
/// </remarks>
public sealed record CommandPalette(CommandPaletteState State, ICommandRunner Commands) : UiView
{
    /// <summary>
    /// How wide the palette is, the popup's own edge included. The place it opens under is as wide, so centring that
    /// centres the palette.
    /// </summary>
    public const float Width = 560f;

    public const string PanelId = "palette";
    public const string FieldId = "palette-field";

    /// <summary>The id of the line that says why a command was refused.</summary>
    public const string RefusalId = "palette-refusal";

    /// <summary>The id of the line that shows instead of a list when nothing fits.</summary>
    public const string EmptyId = "palette-empty";

    /// <summary>The id of the row for the command with this name.</summary>
    public static string RowId(string command) => "palette:" + command;

    protected override UiView Build()
    {
        bool open = Use(() => State.Open);
        return new VStack()
            .Frame(width: Width, height: 0f)
            .Popover(open, State.Close, new CommandPaletteContent(State, Commands));
    }
}

/// <summary>What the popup holds: the box, what fits it, and why the last command was refused.</summary>
internal sealed record CommandPaletteContent(CommandPaletteState State, ICommandRunner Commands) : UiView
{
    /// <summary>The room a popup of Super's leaves on each side of what's in it.</summary>
    private const float PopupPadding = 12f;

    private const float FieldHeight = 28f;

    /// <summary>How far in from the sides the text of the box, the rows and the lines under them starts.</summary>
    public const float Inset = 10f;

    protected override UiView Build()
    {
        string query = Use(() => State.Query);
        string? refusal = Use(() => State.Refusal);
        int focuses = Use(() => State.Focuses);
        var left = UseState(0);
        int timesLeft = left.Value;
        var theme = Environment.Theme;

        return new VStack(HorizontalAlignment.Leading, 8f)
        {
            // Super gives the keyboard to a field marked for it when the field appears, so another name, which makes it
            // a new field, is what gives it the keyboard again.
            new CommandPaletteField(State, Commands, query, () => left.Value = timesLeft + 1)
                .Id($"palette-field:{focuses}:{timesLeft}"),
            Found(query),
            refusal is null
                ? null
                : new Text(refusal).FontSize(12f).Foreground(theme.Colors.Warning).Padding(Inset, 0f).Id(CommandPalette.RefusalId),
        }
        .Frame(width: CommandPalette.Width - 2f * PopupPadding, alignment: Alignment.TopLeading)
        .Id(CommandPalette.PanelId)
        .ControlSize(ControlSize.Small)

        // A text field takes three quarters of the padding controls have here, so this is what makes it leave the inset.
        .Theme(theme with { Small = theme.Small with { Height = FieldHeight, FontSize = 13f, Padding = Inset / 0.75f } });
    }

    /// <summary>
    /// The commands that fit, or how the one being written is written. Naming the list after the search makes it a new
    /// one for each, so each starts at its top.
    /// </summary>
    private UiView Found(string query)
    {
        var matches = Use(() => State.Matches);
        if (Use(() => State.Written) is { } written)
        {
            return Usage(written).Id(CommandPalette.RowId(written.Name));
        }

        return matches.Count == 0
            ? new Text("No command matches.").FontSize(13f).Foreground(Tone.Muted).Padding(Inset, 4f).Id(CommandPalette.EmptyId)
            : new CommandPaletteList(State, Commands, matches).Id("palette-list:" + query);
    }

    /// <summary>What to type after a command's name. It wraps where a row is cut off, as all of it is needed now.</summary>
    private static UiView Usage(IEditorCommand command) => new VStack(HorizontalAlignment.Leading, 2f)
    {
        new Text(command.Usage).FontSize(13f),
        new Text(command.Summary).FontSize(12f).Foreground(Tone.Muted),
        command.Example == command.Usage ? null : new Text("Such as: " + command.Example).FontSize(12f).Foreground(Tone.Muted),
    }
    .Padding(Inset, 4f);
}

/// <summary>
/// The box. It has the keyboard for as long as the palette is open: a click on anything else in the palette, such as the
/// scroll bar or the empty edge, takes that away, and then <paramref name="OnLeave"/> has to make it a new box.
/// </summary>
internal sealed record CommandPaletteField(CommandPaletteState State, ICommandRunner Commands, string Query, Action OnLeave) : UiView
{
    protected override UiView Build()
    {
        // The arrows, Escape and the shortcuts are the editor's to read while someone types here.
        var field = new TextField("Type a command", Query, State.Search)
        {
            SharesKeys = true,
            OnSubmit = text => State.Enter(text, Commands),
        };
        return new LeavableField(field, UseState(false), OnLeave).Id(CommandPalette.FieldId).DefaultFocus();
    }
}
