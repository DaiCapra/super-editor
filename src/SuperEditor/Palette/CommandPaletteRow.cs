using Super;
using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Commands;

namespace SuperEditor.Palette;

/// <summary>What fits, a few rows of it at a time, with the highlighted one always among those.</summary>
internal sealed record CommandPaletteList(CommandPaletteState State, ICommandRunner Commands, IReadOnlyList<PaletteMatch> Matches) : UiView
{
    /// <summary>How many rows show at once. The rest scroll.</summary>
    public const int MostRows = 8;

    protected override UiView Build()
    {
        int highlighted = Use(() => State.Highlighted);
        int steps = Use(() => State.Steps);
        var picked = Matches.ElementAtOrDefault(highlighted);

        // The list moves only when the highlight would leave it, and then no further than it has to.
        var top = UseState(0);
        int first = Math.Clamp(top.Value, highlighted - MostRows + 1, highlighted);
        top.Value = first;

        // A scroll view goes to its offset only when the number is another one, so every second step asks for a place a
        // hair further down, and a step finds the highlight again after the wheel has moved the list.
        return new ScrollView(Offset: first * CommandPaletteRow.Height + (steps % 2) * 0.01f)
        {
            // A letter or two can fit thousands of files, so only the rows near the ones in sight are made.
            new LazyVStack<PaletteMatch>(
                Matches,
                match => new CommandPaletteRow(State, Commands, match, match == picked).Id(match.RowId),
                CommandPaletteRow.Height),
        }
        .Frame(
            maxWidth: UiExtensions.Infinity,
            maxHeight: Math.Min(Matches.Count, MostRows) * CommandPaletteRow.Height,
            alignment: Alignment.TopLeading);
    }
}

/// <summary>One row of the list. A click picks what's on it.</summary>
internal sealed record CommandPaletteRow(CommandPaletteState State, ICommandRunner Commands, PaletteMatch Match, bool Highlighted) : UiView
{
    public const float Height = 40f;

    private const float GlyphSize = 20f;

    protected override UiView Build()
    {
        var theme = Environment.Theme;
        var colors = theme.Colors;

        // On the highlight's blue the muted grey is hard to read.
        var quiet = Highlighted ? colors.MutedForeground.Mix(colors.Foreground, 0.5f) : colors.MutedForeground;
        var (name, about, content) = Match switch
        {
            CommandMatch { Command: var command } => (command.Name, command.Summary, OfCommand(command, quiet)),
            FileMatch file => (file.Name, ContentFolder.InProject(file.Item.Path), OfFile(file, quiet)),
            _ => throw new InvalidOperationException($"The palette has no row for {Match}."),
        };

        // The box keeps the keyboard, and Up and Down move the highlight.
        return EditorLook.Clickable(
            look => content
                .Padding(CommandPaletteContent.Inset, 0f)
                .AsRow(Height, Highlighted, look.Hovered, colors)
                .CornerRadius(theme.RadiusSmall),
            () => State.Pick(Match, Commands))
        .Semantics(UiRole.Option, name, about, Highlighted);
    }

    /// <summary>A command: its name and what comes after that, over what it does.</summary>
    private UiView OfCommand(EditorCommand command, Color quiet) => new VStack(HorizontalAlignment.Leading, 1f)
    {
        new HStack(VerticalAlignment.Center, 8f)
        {
            Name(command.Name).LayoutPriority(1f),
            command.Arguments.Length == 0 ? null : Quiet(command.Arguments, quiet),
        },
        Quiet(command.Summary, quiet),
    };

    /// <summary>A file: a drawing of its kind, its name over the folder it's in, and what the kind is called at the end.</summary>
    private UiView OfFile(FileMatch file, Color quiet) => new HStack(VerticalAlignment.Center, 10f)
    {
        FileLook.Glyph(file.Item.Kind, GlyphSize),
        new VStack(HorizontalAlignment.Leading, 1f)
        {
            Name(file.Name),
            Quiet(ContentFolder.InProject(file.Item.Folder), quiet),
        },
        new Spacer(),
        Quiet(FileLook.NameOf(file.Item.Kind).One, quiet).LayoutPriority(1f),
    };

    private UiView Name(string name) =>
        new Text(name).FontSize(13f).Foreground(EditorLook.RowInk(Highlighted, Environment.Theme.Colors)).LineLimit(1);

    private static UiView Quiet(string text, Color quiet) => new Text(text).FontSize(12f).Foreground(quiet).LineLimit(1);
}
