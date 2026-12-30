using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Hierarchy;
using SuperEditor.Keyboard;
using SuperEditor.Play;
using SuperEditor.Records;
using SuperEditor.SceneView;
using SuperEditor.Settings;
using SuperEditor.Docking;

namespace SuperEditor.Tests.Play;

public sealed class GameViewTests : IDisposable
{
    private readonly TempGame _game = new();
    private readonly TempProject _project = TempProject.Yard(SceneView.SceneViewHost.Yard);
    private readonly FakeHost _host = new();
    private readonly HeadlessRun<EditorGame> _run;

    public GameViewTests() => _run = Editor.Start(_project.Open("near"), _game.Play, gameView: new GameView(_game.Play) { Host = _host });

    private GameView View => _run.Game.GameView;

    public void Dispose()
    {
        _run.Dispose();
        _project.Dispose();
        _game.Dispose();
    }

    /// <summary>The scene view's place with the tabs of the scenes over it, which is all the room a panel has there.</summary>
    private static UiRect WithTabs(UiRect view) => view with { Y = view.Y - SceneTabs.Height, Height = view.Height + SceneTabs.Height };

    [Fact]
    public void Shows_the_scene_and_the_game_in_turn_by_their_tabs_and_by_their_keys()
    {
        var pane = WithTabs(_run.FrameOf("scene-view"));
        Assert.True(_run.Element(DockHeader.TabId(EditorPanel.Scene)).Checked);

        _run.Click(DockHeader.TabId(EditorPanel.Game));
        Assert.False(_run.Has("scene-view"));
        Assert.Equal(pane, _run.FrameOf(GameViewPane.DockedId));
        Assert.True(_run.Element(DockHeader.TabId(EditorPanel.Game)).Checked);
        Assert.False(_run.Has(GameViewPane.NoteId));
        Assert.True(_run.Has("hierarchy"));

        _run.PressWith(Key.LeftControl, Key.D1);
        Assert.True(_run.Has("scene-view"));
        _run.PressWith(Key.LeftControl, Key.D2);
        Assert.True(_run.Has(GameViewPane.DockedId));
        _run.Click(DockHeader.TabId(EditorPanel.Scene));
        Assert.True(_run.Has("scene-view"));
    }

    [Fact]
    public void Play_brings_up_the_game_inside_the_window_with_the_keyboard_and_the_scene_comes_back_after_it()
    {
        var build = StartBuild();
        Assert.True(View.Showing);
        ShowsOnlyTheRing();

        var game = Finish(build);
        Assert.Equal(["--parent-window", FakeHost.Handle.ToString()], game.Command.Arguments.TakeLast(2));
        ShowsOnlyTheRing();
        Assert.False(_host.Shown);

        _host.HasGame = true;
        _run.Ticks(2);
        Assert.True(_host.Shown);
        Assert.False(_run.Has(GameViewPane.RingId));
        Assert.Equal(1, _host.Focused);
        var pane = WithTabs(_run.Game.Viewport.Pane);
        Assert.Equal(new WindowBounds((int)pane.X, (int)pane.Y, (int)pane.Right, (int)pane.Bottom), _host.Bounds);

        _host.HasGame = false;
        game.Exit(0);
        _run.Ticks(3);
        Assert.False(_host.Shown);
        Assert.True(_run.Has("scene-view"));
    }

    [Fact]
    public void Leaves_the_tab_that_was_chosen_during_the_game_when_it_ends()
    {
        var game = PlayInside();
        _run.Click(DockHeader.TabId(EditorPanel.Scene));
        Assert.False(_host.Shown);
        _run.Click(DockHeader.TabId(EditorPanel.Game));
        Assert.True(_host.Shown);
        Assert.Equal(2, _host.Focused);

        _host.HasGame = false;
        game.Exit(0);
        _run.Ticks(3);
        Assert.True(View.Showing);
        Assert.False(_run.Has(GameViewPane.NoteId));
    }

    [Fact]
    public void Counts_someone_who_plays_the_game_in_its_tab_as_being_at_the_editor()
    {
        PlayInside();
        Assert.True(_run.Game.Attended);

        // Windows takes the focus from the editor's window when the game inside it gets the keyboard.
        _run.Input.LoseFocus();
        _run.Ticks(2);
        Assert.False(_run.Game.Attended);
        _host.HasKeyboard = true;
        _run.Ticks(1);
        Assert.True(_run.Game.Attended);
    }

    [Fact]
    public void Starts_and_stops_the_game_with_F5_and_F6()
    {
        _run.Press(Key.F6);
        Assert.Equal(PlayState.Stopped, _game.Play.State);

        _run.Press(Key.F5);
        Assert.Equal(PlayState.Building, _game.Play.State);

        _run.Press(Key.F6);
        TempGame.Until(_game.Play, () => _game.Play.State == PlayState.Stopped, "the build to stop", () => _run.Ticks(1));
    }

    [Fact]
    public void Stops_the_game_that_plays_with_F5_from_the_editor()
    {
        var game = PlayInside();
        int started = _game.Programs.Started.Count;

        _run.Press(Key.F5);
        UntilStopped();

        Assert.True(game.Killed);
        Assert.Equal(started, _game.Programs.Started.Count);
    }

    [Fact]
    public void Stops_the_game_once_for_a_press_of_F6_that_only_the_game_gets_and_never_for_F5()
    {
        var game = PlayInside();
        _host.HasKeyboard = true;

        _host.Held = new KeyChord(Key.F5);
        _run.Ticks(5);
        Assert.Equal(PlayState.Playing, _game.Play.State);
        Assert.Equal(2, _game.Programs.Started.Count);

        _host.Held = new KeyChord(Key.F6);
        TempGame.Until(_game.Play, () => _game.Play.State == PlayState.Stopped, "the game to stop", () => _run.Ticks(1));
        Assert.True(game.Killed);

        // Still held, it doesn't stop the next one too.
        _run.Press(Key.F5);
        TempGame.Until(_game.Play, () => _game.Play.State == PlayState.Playing, "the next game to start", () => _run.Ticks(1));
        _run.Ticks(5);
        Assert.Equal(PlayState.Playing, _game.Play.State);
        Assert.NotSame(game, _game.Programs.Last);
        Assert.False(_game.Programs.Last.Killed);
    }

    [Fact]
    public void Starts_and_stops_in_turn_with_the_same_keys_for_both()
    {
        ShareKeys();
        _run.Press(Key.F5);
        Assert.Equal(PlayState.Building, _game.Play.State);

        _run.Press(Key.F5);
        UntilStopped();

        var game = PlayInside();
        int started = _game.Programs.Started.Count;
        _run.Press(Key.F5);
        UntilStopped();
        Assert.True(game.Killed);
        _run.Ticks(20);
        Assert.Equal(PlayState.Stopped, _game.Play.State);
        Assert.Equal(started, _game.Programs.Started.Count);

        _run.Press(Key.F5);
        Assert.Equal(PlayState.Building, _game.Play.State);
    }

    [Fact]
    public void Keys_held_as_the_game_ends_do_not_start_it_again()
    {
        ShareKeys();
        PlayInside();
        _host.HasKeyboard = true;
        _host.Held = new KeyChord(Key.F5);
        UntilStopped();

        // The editor has the keyboard again, and hears of the key that's still down as of one pressed now.
        _host.HasKeyboard = false;
        _run.Press(Key.F5);
        Assert.Equal(PlayState.Stopped, _game.Play.State);

        _host.Held = null;
        _run.Ticks(2);
        _run.Press(Key.F5);
        Assert.Equal(PlayState.Building, _game.Play.State);
    }

    [Fact]
    public void Keys_held_since_before_the_game_had_the_keyboard_do_not_stop_it()
    {
        ShareKeys();
        _host.Held = new KeyChord(Key.F5);
        _run.Ticks(2);
        PlayInside();

        _host.HasKeyboard = true;
        _run.Ticks(5);
        Assert.Equal(PlayState.Playing, _game.Play.State);

        _host.Held = null;
        _run.Ticks(2);
        _host.Held = new KeyChord(Key.F5);
        UntilStopped();
    }

    private void ShareKeys() => _run.Game.Settings.Change(settings => Shortcuts.Stop.Set(settings, new KeyChord(Key.F5)));

    private void UntilStopped() =>
        TempGame.Until(_game.Play, () => _game.Play.State == PlayState.Stopped, "the game to stop", () => _run.Ticks(1));

    [Fact]
    public void Plays_in_a_window_of_its_own_when_the_settings_say_so()
    {
        _run.Game.Settings.Change(settings => settings.PlayInside = false);
        var game = Finish(StartBuild());

        Assert.DoesNotContain("--parent-window", game.Command.Arguments);
        Assert.True(_run.Has("scene-view"));
        _run.Click(DockHeader.TabId(EditorPanel.Game));
        Assert.True(_run.Shows("Demo plays in a window of its own."));
        Assert.False(_run.Has(GameViewPane.RingId));
        Assert.False(_host.Shown);
    }

    [Fact]
    public void Plays_in_a_window_of_its_own_where_nothing_can_hold_it()
    {
        _host.Opens = false;
        Assert.DoesNotContain("--parent-window", Finish(StartBuild()).Command.Arguments);
        Assert.True(_run.Shows("Demo plays in a window of its own."));
    }

    [Fact]
    public void Makes_way_for_a_menu_the_palette_and_the_settings_and_comes_back_after_them()
    {
        PlayInside();
        _run.MoveTo(_run.FrameOf("properties").Middle, ticks: 20);
        Assert.True(_host.Shown);

        _run.Click(HierarchyPanel.RowId("near"), MouseButton.Right);
        _run.Ticks(20);
        Assert.Contains(_run.Elements, element => element.Role == UiRole.MenuItem);
        Assert.False(_host.Shown);
        _run.Press(Key.Escape);
        _run.Ticks(20);
        Assert.True(_host.Shown);

        _run.Game.Palette.Show();
        _run.Ticks(2);
        Assert.False(_host.Shown);
        _run.Game.Palette.Close();
        _run.Ticks(20);
        Assert.True(_host.Shown);

        _run.Game.SettingsWindow.Show();
        _run.Ticks(2);
        Assert.False(_host.Shown);
        _run.Game.SettingsWindow.Close();
        _run.Ticks(20);
        Assert.True(_host.Shown);
        Assert.Equal(1, _host.Focused);
    }

    [Fact]
    public void Stays_while_the_mouse_goes_over_every_part_of_the_window()
    {
        PlayInside();
        _run.Game.Panels.ShowLog(true);
        _run.Ticks(3);
        foreach (string part in new[] { "title-bar", "hierarchy", DockHeader.HeaderId(EditorPanel.Hierarchy), DockHeader.HeaderId(EditorPanel.Scene), GameViewPane.DockedId, "properties", "log", "status-bar" })
        {
            _run.MoveTo(_run.FrameOf(part).Middle, ticks: 20);
            Assert.True(_host.Shown, $"The game went away with the mouse over {part}.");
        }
    }

    [Fact]
    public void Records_show_in_place_of_the_game_and_the_game_comes_back_by_its_tab()
    {
        PlayInside();
        _run.Click(DockHeader.TabId(EditorPanel.Records));
        Assert.False(_host.Shown);
        Assert.True(_run.Has("records"));

        _run.Click(DockHeader.TabId(EditorPanel.Game));
        Assert.True(_host.Shown);
        Assert.False(_run.Has("records"));
    }

    [Fact]
    public void Commands_that_aim_the_camera_show_the_scene()
    {
        _run.Click(DockHeader.TabId(EditorPanel.Game));
        _run.Game.Commands.Run("camera view top");
        _run.Ticks(1);
        Assert.True(_run.Has("scene-view"));
    }

    [Fact]
    public void Leaves_the_mouse_and_keys_of_the_scene_alone_behind_the_game_and_draws_no_picture()
    {
        var camera = _run.Service<SceneSession>().Camera;
        _run.Click(DockHeader.TabId(EditorPanel.Game));
        var before = camera.Current;
        _run.Wheel(_run.FrameOf(GameViewPane.DockedId).Middle, 3f);
        Assert.Equal(before, camera.Current);
        Assert.True(Assert.Single(_run.Service<InnerGames>().Running).Hidden);
        _run.Click(DockHeader.TabId(EditorPanel.Scene));
        Assert.False(Assert.Single(_run.Service<InnerGames>().Running).Hidden);
    }

    [Fact]
    public void Gives_the_game_the_whole_window_while_it_plays_when_that_is_turned_on()
    {
        _run.Click(DockHeader.TabId(EditorPanel.Game));
        var pane = _run.FrameOf(GameViewPane.DockedId);
        _run.Click("maximize-game");
        Assert.True(_run.Element("maximize-game").Checked);
        Assert.Equal(pane, _run.FrameOf(GameViewPane.DockedId));
        Assert.True(_run.Has("hierarchy"));

        var game = PlayInside();
        _run.Ticks(2);
        Assert.False(_run.Has("hierarchy"));
        var full = _run.FrameOf(GameViewPane.DockedId);
        Assert.Equal(0f, full.X);
        Assert.Equal(1280f, full.Width);
        Assert.Equal(new WindowBounds((int)full.X, (int)full.Y, (int)full.Right, (int)full.Bottom), _host.Bounds);

        _host.HasGame = false;
        game.Exit(0);
        _run.Ticks(3);
        Assert.True(_run.Has("hierarchy"));
        Assert.Equal(pane, _run.FrameOf(GameViewPane.DockedId));
    }

    [Fact]
    public void Turns_the_whole_window_on_and_off_during_the_game_and_gives_it_the_keyboard_with_more_room()
    {
        PlayInside();
        var pane = _run.FrameOf(GameViewPane.DockedId);
        int focused = _host.Focused;

        _run.Click("maximize-game");
        _run.Ticks(2);
        Assert.False(_run.Has("hierarchy"));
        Assert.Equal(focused + 1, _host.Focused);

        _run.Click("maximize-game");
        _run.Ticks(2);
        Assert.True(_run.Has("hierarchy"));
        Assert.Equal(pane, _run.FrameOf(GameViewPane.DockedId));
        Assert.Equal(focused + 1, _host.Focused);
    }

    [Fact]
    public void Puts_the_panels_back_when_one_of_them_is_asked_for_during_the_game()
    {
        _run.Click(DockHeader.TabId(EditorPanel.Game));
        _run.Click("maximize-game");
        PlayInside();
        _run.Ticks(2);
        Assert.False(_run.Has("hierarchy"));

        _run.Click("toggle-log");
        _run.Ticks(2);
        Assert.True(_run.Has("hierarchy"));
        Assert.True(_run.Game.Panels.LogOpen);
    }

    [Fact]
    public void Covers_the_whole_window_with_the_game_alone_while_it_plays_borderless()
    {
        _run.Click(DockHeader.TabId(EditorPanel.Game));
        var pane = _run.FrameOf(GameViewPane.DockedId);
        _run.Click("borderless-game");
        Assert.True(_run.Element("borderless-game").Checked);
        Assert.False(View.Borderless);

        var game = PlayInside();
        _run.Ticks(2);
        Assert.True(View.Borderless);
        Assert.Equal(new UiRect(0f, 0f, 1280f, 720f), _run.FrameOf(GameViewPane.BorderlessId));
        Assert.Equal(new WindowBounds(0, 0, 1280, 720), _host.Bounds);

        _host.HasGame = false;
        game.Exit(0);
        _run.Ticks(3);
        Assert.False(View.Borderless);
        Assert.False(_run.Has(GameViewPane.BorderlessId));
        Assert.Equal(pane, _run.FrameOf(GameViewPane.DockedId));
    }

    [Fact]
    public void Turns_borderless_on_and_off_with_F11_that_only_the_game_gets()
    {
        PlayInside();
        var pane = _host.Bounds;
        int focused = _host.Focused;
        _host.HasKeyboard = true;

        _host.Held = new KeyChord(Key.F11);
        _run.Ticks(5);
        Assert.True(_run.Game.Settings.Values.BorderlessGame);
        Assert.Equal(new WindowBounds(0, 0, 1280, 720), _host.Bounds);
        Assert.Equal(focused + 1, _host.Focused);

        _host.Held = null;
        _run.Ticks(2);
        _host.Held = new KeyChord(Key.F11);
        _run.Ticks(5);
        Assert.False(_run.Game.Settings.Values.BorderlessGame);
        Assert.Equal(pane, _host.Bounds);
    }

    [Fact]
    public void Leaves_F11_alone_while_no_game_is_going()
    {
        _run.Press(Key.F11);
        Assert.False(_run.Game.Settings.Values.BorderlessGame);

        _run.Press(Key.F5);
        _run.Press(Key.F11);
        Assert.True(_run.Game.Settings.Values.BorderlessGame);
    }

    /// <summary>Checks that a ring turns while the game loads, and that nothing in the window says in words what it's doing.</summary>
    private void ShowsOnlyTheRing()
    {
        Assert.True(_run.Has(GameViewPane.RingId));
        Assert.False(_run.Has(GameViewPane.NoteId));
        Assert.DoesNotContain(_run.ShownText, shown => shown.Text.EndsWith('…'));
    }

    private FakeProgram PlayInside()
    {
        var game = Finish(StartBuild());
        _host.HasGame = true;
        _run.Ticks(2);
        Assert.True(_host.Shown);
        return game;
    }

    private FakeProgram StartBuild()
    {
        int before = _game.Programs.Started.Count;
        _game.Play.Play();
        TempGame.Until(_game.Play, () => _game.Programs.Started.Count == before + 1, "the build to start", () => _run.Ticks(1));
        _run.Ticks(1);
        return _game.Programs.Last;
    }

    private FakeProgram Finish(FakeProgram build)
    {
        int before = _game.Programs.Started.Count;
        _game.MakeExe();
        build.Exit(0);
        TempGame.Until(_game.Play, () => _game.Programs.Started.Count == before + 1, "the game to start", () => _run.Ticks(1));
        _run.Ticks(1);
        return _game.Programs.Last;
    }

    /// <summary>A place for a game with no window in it.</summary>
    private sealed class FakeHost : IGameHost
    {
        public const int Handle = 4711;

        public bool Opens { get; set; } = true;

        public bool IsSupported => true;

        public bool HasGame { get; set; }

        public bool Shown { get; private set; }

        public WindowBounds Bounds { get; private set; }

        public int Focused { get; private set; }

        public nint Open() => Opens ? Handle : 0;

        public nint OpenWaiting() => 0;

        public bool TakeWaiting() => false;

        public bool CloseWaiting() => false;

        public bool CloseGame() => false;

        public void Place(WindowBounds bounds, bool shown) => (Bounds, Shown) = (bounds, shown);

        public void Focus() => Focused++;

        public bool HasKeyboard { get; set; }

        /// <summary>The keys that are down, in whichever window.</summary>
        public KeyChord? Held { get; set; }

        public bool Holds(KeyChord keys) => Held == keys;
    }
}
