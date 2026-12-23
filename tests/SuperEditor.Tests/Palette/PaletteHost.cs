using Microsoft.Extensions.DependencyInjection;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Palette;
using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.Palette;

/// <summary>
/// The command palette with nothing of the editor round it: along the top of the screen, over a button, with a text field
/// at the bottom that can have the keyboard. The commands are only noted. As the editor does, it reads Up, Down and
/// Escape itself.
/// </summary>
internal sealed class PaletteHost(CommandPaletteState state, NotingRunner runner, Input input) : IGame
{
    /// <summary>The id of the button under the palette.</summary>
    public const string Under = "under";

    /// <summary>The id of the text field beside the palette.</summary>
    public const string Elsewhere = "elsewhere";

    /// <summary>More ticks than a popup takes to ease in, after which it stays where it is.</summary>
    private const int Settled = 10;

    private UiView? _ui;

    /// <summary>The commands it lists unless it's told otherwise: two that take arguments and two that don't.</summary>
    public static IReadOnlyList<IEditorCommand> Few { get; } =
        [new SceneSetCommand(), new SceneUnsetCommand(), new UndoCommand(), new RedoCommand()];

    /// <summary>More commands than show at once, named by <see cref="Nth"/>.</summary>
    public static IReadOnlyList<IEditorCommand> Many { get; } =
        [.. Enumerable.Range(0, 20).Select(i => new ListedCommand(Nth(i), "", "One of many."))];

    public CommandPaletteState State => state;

    public NotingRunner Runner => runner;

    /// <summary>How often the button under the palette was clicked.</summary>
    public int Clicks { get; private set; }

    /// <summary>What's in the text field beside the palette.</summary>
    public string Text { get; private set; } = "";

    public static string Nth(int index) => $"command {index:00}";

    /// <summary>A host with the palette closed, after its first frames.</summary>
    public static HeadlessRun<PaletteHost> Start(IReadOnlyList<IEditorCommand>? commands = null, NotingRunner? runner = null)
    {
        var run = HeadlessGame.Create<PaletteHost>(1, services => services
            .AddSingleton(new CommandPaletteState(commands ?? Few))
            .AddSingleton(runner ?? new NotingRunner()));
        run.Ticks(2);
        return run;
    }

    /// <summary>A host with the palette open and this in its box, once it has eased in.</summary>
    public static HeadlessRun<PaletteHost> StartOpen(IReadOnlyList<IEditorCommand>? commands = null, NotingRunner? runner = null, string query = "")
    {
        var run = Start(commands, runner);
        run.Game.State.Show(query);
        run.Ticks(Settled);
        return run;
    }

    public void Update(GameTime time)
    {
        if (!state.Open)
        {
            return;
        }

        if (input.Pressed(Key.Down))
        {
            state.Step(1);
        }
        else if (input.Pressed(Key.Up))
        {
            state.Step(-1);
        }
        else if (input.Pressed(Key.Escape))
        {
            state.Close();
        }
    }

    public UiView? Ui => _ui ??= new PaletteHostView(this)
        .Overlay(new CommandPalette(state, runner), Alignment.Top)
        .Theme(Theme.Dark);

    /// <summary>What's under the palette.</summary>
    private sealed record PaletteHostView(PaletteHost Host) : UiView
    {
        protected override UiView Build() => new VStack
        {
            new Button("Under", () => Host.Clicks++).Id(Under),
            new Spacer(),
            new TextField("Elsewhere", Use(() => Host.Text), text => Host.Text = text).Id(Elsewhere).Frame(width: 200f),
        }
        .Padding(40f)
        .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity);
    }
}
