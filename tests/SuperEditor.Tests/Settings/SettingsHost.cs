using Microsoft.Extensions.DependencyInjection;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Settings;

namespace SuperEditor.Tests.Settings;

/// <summary>
/// The settings window with nothing of the editor round it: the overlay over the whole screen, with a button under its
/// middle, and under that the game itself. Both count what reaches them, so a test can tell what the mouse got through to.
/// </summary>
internal sealed class SettingsHost(SettingsStore store, SettingsWindowState state, IReadOnlyList<SettingsPage> pages, Input input) : IGame
{
    /// <summary>The id of the button under the overlay.</summary>
    public const string Under = "under";

    private UiView? _ui;

    public SettingsStore Store => store;

    public SettingsWindowState State => state;

    /// <summary>How often the button under the overlay was clicked.</summary>
    public int Clicks { get; private set; }

    /// <summary>How often the game saw the left button go down, which it does only where the interface has nothing.</summary>
    public int Presses { get; private set; }

    /// <summary>How far the game saw the wheel turn.</summary>
    public float Turned { get; private set; }

    /// <summary>Whether the interface had the mouse in the last tick, which the scene view asks before it moves the camera.</summary>
    public bool OverUi { get; private set; }

    /// <summary>How often the game saw Escape go down, which it doesn't while a text field takes it.</summary>
    public int Escapes { get; private set; }

    /// <summary>A host with the window closed, after its first frames. The editor's own pages and settings unless told otherwise.</summary>
    public static HeadlessRun<SettingsHost> Start(IReadOnlyList<SettingsPage>? pages = null, SettingsStore? store = null)
    {
        var run = HeadlessGame.Create<SettingsHost>(1, services => services
            .AddSingleton(store ?? new SettingsStore())
            .AddSingleton(new SettingsWindowState())
            .AddSingleton(pages ?? SettingsCatalog.Pages));
        run.Ticks(2);
        return run;
    }

    /// <summary>A host with the window open, on this page or else the first.</summary>
    public static HeadlessRun<SettingsHost> StartOpen(IReadOnlyList<SettingsPage>? pages = null, SettingsStore? store = null, string? page = null)
    {
        var run = Start(pages, store);
        run.Game.State.Show(page);
        run.Ticks(2);
        return run;
    }

    public void Update(GameTime time)
    {
        Presses += input.Pressed(MouseButton.Left) ? 1 : 0;
        Turned += input.Mouse.Scroll;
        OverUi = input.Mouse.OverUi;
        Escapes += input.Pressed(Key.Escape) ? 1 : 0;
    }

    public UiView? Ui => _ui ??= new ZStack
    {
        new Button("Under", () => Clicks++).Id(Under),
        new SettingsOverlay(store, state, pages),
    }
    .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity)
    .Theme(Theme.Dark);
}
