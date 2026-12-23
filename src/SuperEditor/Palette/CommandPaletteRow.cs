using Super.Ui;
using SuperEditor.Commands;

namespace SuperEditor.Palette;

/// <summary>The commands that fit, a few of them at a time, with the highlighted one always among those.</summary>
internal sealed record CommandPaletteList(CommandPaletteState State, ICommandRunner Commands, IReadOnlyList<IEditorCommand> Matches) : UiView
{
    /// <summary>How many rows show at once. The rest scroll.</summary>
    public const int MostRows = 8;

    protected override UiView Build()
    {
        int highlighted = Use(() => State.Highlighted);
        int steps = Use(() => State.Steps);

        // The list moves only when the highlight would leave it, and then no further than it has to.
        var top = UseState(0);
        int first = Math.Clamp(top.Value, highlighted - MostRows + 1, highlighted);
        top.Value = first;

        // A scroll view goes to its offset only when the number is another one, so every second step asks for a place a
        // hair further down, and a step finds the highlight again after the wheel has moved the list.
        var rows = new ScrollView(Offset: first * CommandPaletteRow.Height + (steps % 2) * 0.01f);
        for (int i = 0; i < Matches.Count; i++)
        {
            rows.Add(new CommandPaletteRow(State, Commands, Matches[i], i == highlighted).Id(CommandPalette.RowId(Matches[i].Name)));
        }

        return rows.Frame(
            maxWidth: UiExtensions.Infinity,
            maxHeight: Math.Min(Matches.Count, MostRows) * CommandPaletteRow.Height,
            alignment: Alignment.TopLeading);
    }
}

/// <summary>One command in the list: its name and what comes after that, over what it does. A click picks it.</summary>
internal sealed record CommandPaletteRow(CommandPaletteState State, ICommandRunner Commands, IEditorCommand Command, bool Highlighted) : UiView
{
    public const float Height = 40f;

    protected override UiView Build()
    {
        var theme = Environment.Theme;
        var colors = theme.Colors;

        // On the highlight's blue the muted grey is hard to read.
        var quiet = Highlighted ? colors.MutedForeground.Mix(colors.Foreground, 0.5f) : colors.MutedForeground;
        return new Pressable(
            look => new VStack(HorizontalAlignment.Leading, 1f)
            {
                new HStack(VerticalAlignment.Center, 8f)
                {
                    new Text(Command.Name).FontSize(13f).Foreground(EditorLook.RowInk(Highlighted, colors)).LineLimit(1).LayoutPriority(1f),
                    Command.Arguments.Length == 0 ? null : new Text(Command.Arguments).FontSize(12f).Foreground(quiet).LineLimit(1),
                },
                new Text(Command.Summary).FontSize(12f).Foreground(quiet).LineLimit(1),
            }
            .Padding(CommandPaletteContent.Inset, 0f)
            .Frame(height: Height, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)
            .Background(EditorLook.RowFill(Highlighted, look.Hovered, colors))
            .CornerRadius(theme.RadiusSmall),
            () => State.Pick(Command, Commands))
        {
            // The box keeps the keyboard, and Up and Down move the highlight.
            Focusable = false,
        }
        .Semantics(UiRole.Option, Command.Name, Command.Summary, Highlighted);
    }
}
