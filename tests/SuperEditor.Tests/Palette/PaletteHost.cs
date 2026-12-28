using Microsoft.Extensions.DependencyInjection;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Fonts;
using SuperEditor.Palette;
using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.Palette;

/// <summary>
/// The command palette with nothing of the editor round it: along the top of the screen, over a button, with a text field
/// at the bottom that can have the keyboard. The commands are only noted. It has the palette's keys, as the editor does.
/// </summary>
internal sealed class PaletteHost(CommandPaletteState state, NotingRunner runner, Input input) : IGame
{
    /// <summary>The id of the button under the palette.</summary>
    public const string Under = "under";

    /// <summary>The id of the text field beside the palette.</summary>
    public const string Elsewhere = "elsewhere";

    /// <summary>More ticks than a popup takes to ease in, after which it stays where it is.</summary>
    private const int Settled = 10;

    private readonly CommandPaletteKeys _keys = new(input, state, new SuperEditor.Settings.EditorSettings());

    private UiView? _ui;

    /// <summary>The commands it lists unless it's told otherwise: two that take arguments and two that don't.</summary>
    public static IReadOnlyList<EditorCommand> Few { get; } =
        [.. CommandList.All.Where(command => command.Name is "scene set" or "scene unset" or "undo" or "redo")];

    /// <summary>More commands than show at once, named by <see cref="Nth"/>.</summary>
    public static IReadOnlyList<EditorCommand> Many { get; } =
        [.. Enumerable.Range(0, 20).Select(i => new ListedCommand(Nth(i), "", "One of many."))];

    public CommandPaletteState State { get; } = state;

    public NotingRunner Runner => runner;

    /// <summary>How often the button under the palette was clicked.</summary>
    public int Clicks { get; private set; }

    public static string Nth(int index) => $"command {index:00}";

    /// <summary>A host with the palette closed, after its first frames.</summary>
    public static HeadlessRun<PaletteHost> Start(IReadOnlyList<EditorCommand>? commands = null, NotingRunner? runner = null)
    {
        var run = HeadlessGame.Create<PaletteHost>(1, services => services
            .AddSingleton(new CommandPaletteState(commands ?? Few))
            .AddSingleton(runner ?? new NotingRunner()));
        run.Ticks(2);
        return run;
    }

    /// <summary>A host with the palette open and this in its box, once it has eased in.</summary>
    public static HeadlessRun<PaletteHost> StartOpen(IReadOnlyList<EditorCommand>? commands = null, NotingRunner? runner = null, string query = "")
    {
        var run = Start(commands, runner);
        run.Game.State.Show(query);
        run.Ticks(Settled);
        return run;
    }

    public void Update(GameTime time) => _keys.Update(time);

    public UiView? Ui => _ui ??= new VStack
    {
        new Button("Under", () => Clicks++).Id(Under),
        new Spacer(),
        new TextField("Elsewhere", "", _ => { }).Id(Elsewhere).Frame(width: 200f),
    }
    .Padding(40f)
    .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity)
    .Overlay(new CommandPalette(State, runner), Alignment.Top)
    .Theme(Theme.Dark)
    .Font(EditorFonts.Body);
}
