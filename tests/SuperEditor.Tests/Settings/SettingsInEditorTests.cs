using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Hierarchy;
using SuperEditor.Settings;
using SuperEditor.Tests.SceneView;

namespace SuperEditor.Tests.Settings;

/// <summary>The settings window in the editor itself: how it's opened, what it keeps the scene from, and what a setting changes.</summary>
public sealed class SettingsInEditorTests : IDisposable
{
    /// <summary>
    /// Crates in front of the camera the tests set. The settings window covers the first two while it's open, and the
    /// last shows over it: the window is wider than the scene view and not as tall.
    /// </summary>
    private const string Yard = """
        {
          "entities": {
            "near": { "transform": { "position": [0, 0, 0] }, "model": "models/crate.glb" },
            "aside": { "transform": { "position": [3, 0, 0] }, "model": "models/crate.glb" },
            "far-above": { "transform": { "position": [0, 4.4, 0] }, "model": "models/crate.glb" },
          },
        }
        """;

    private static readonly Vector3 Near = new(0f, 0.5f, 0f);
    private static readonly Vector3 Aside = new(3f, 0.5f, 0f);
    private static readonly Vector3 FarAbove = new(0f, 4.9f, 0f);

    /// <summary>More ticks than pass between two saves while the window is open.</summary>
    private const int UntilSaved = 40;

    /// <summary>A person's own folder, which a test's runs share as the editor's runs do. It's there once something is saved.</summary>
    private readonly TempFolder _folder = new();

    private readonly SceneViewHost<EditorGame> _host;

    public SettingsInEditorTests() => _host = SceneViewHost.StartEditor(yard: Yard, userData: new UserData(_folder.Root));

    private HeadlessRun<EditorGame> Run => _host.Run;

    private SceneSession Session => _host.Session;

    private SettingsWindowState Window => _host.Game.SettingsWindow;

    private SettingsStore Settings => _host.Game.Settings;

    public void Dispose()
    {
        _host.Dispose();
        _folder.Dispose();
    }

    /// <summary>The editor once more, as another start of the program finds the settings.</summary>
    private HeadlessRun<EditorGame> StartAgain(SceneSession? session = null)
    {
        Run.Dispose();
        return Editor.Start(session ?? _host.Project.Open(), userData: new UserData(_folder.Root));
    }

    /// <summary>The settings as they're kept in the folder.</summary>
    private EditorSettings Saved() => new UserData(_folder.Root).Get<EditorSettings>();

    /// <summary>Opens the window from the title bar on one of its pages.</summary>
    private void OpenSettings(string page)
    {
        Run.Click("open-settings");
        Run.Click(SettingsWindow.TabId(page));
    }

    [Fact]
    public void Opens_from_the_gear_over_the_panels_and_the_scene_view_and_covers_neither_bar()
    {
        var hierarchy = Run.FrameOf("hierarchy");
        var view = Run.FrameOf("scene-view");
        var properties = Run.FrameOf("properties");
        Assert.False(Window.Open);

        Run.Click("open-settings");

        Assert.True(Window.Open);
        var scrim = Run.FrameOf("settings-scrim");
        Assert.Equal(new UiRect(hierarchy.X, hierarchy.Y, properties.Right - hierarchy.X, view.Bottom - hierarchy.Y), scrim);
        Assert.True(Run.FrameOf("title-bar").Bottom <= scrim.Y, "The title bar should stay in reach.");
        Assert.True(scrim.Bottom <= Run.FrameOf("status-bar").Y, "The status bar should stay in sight.");

        var window = Run.FrameOf("settings-window");
        Assert.True(window.X > scrim.X && window.Y > scrim.Y && window.Right < scrim.Right && window.Bottom < scrim.Bottom);
        Assert.Equal(scrim.Middle, window.Middle);

        // It lies over them and takes no room of its own.
        Assert.Equal(hierarchy, Run.FrameOf("hierarchy"));
        Assert.Equal(view, Run.FrameOf("scene-view"));

        Run.Click("open-settings");
        Assert.False(Window.Open);
    }

    [Theory]
    [InlineData(Key.LeftControl)]
    [InlineData(Key.RightControl)]
    public void Opens_and_closes_with_control_and_comma(Key control)
    {
        Run.Press(Key.Comma);
        Assert.False(Window.Open, "A comma alone is no shortcut.");

        Run.PressWith(control, Key.Comma);
        Assert.True(Window.Open);

        Run.PressWith(control, Key.Comma);
        Assert.False(Window.Open);
    }

    [Fact]
    public void Starts_open_on_the_page_it_is_told()
    {
        var window = new SettingsWindowState();
        window.Show("camera");
        using var run = Editor.Start(settingsWindow: window);

        Assert.Same(window, run.Game.SettingsWindow);
        Assert.True(run.Element(SettingsWindow.TabId("camera")).Checked);
    }

    [Fact]
    public void Closes_with_escape_and_leaves_the_selection_which_the_next_escape_clears()
    {
        Session.Select("aside");
        Run.Click("open-settings");

        Run.Press(Key.Escape);
        Assert.False(Window.Open);
        Assert.Equal("aside", Session.Selected);

        Run.Press(Key.Escape);
        Assert.Null(Session.Selected);
    }

    [Fact]
    public void Keeps_the_keys_from_the_hierarchy_and_the_camera_while_it_is_open()
    {
        Session.Select("aside");
        Run.Click("open-settings");

        foreach (var key in new[] { Key.Down, Key.Up, Key.Left, Key.Right, Key.F })
        {
            Run.Press(key);
            Assert.Equal("aside", Session.Selected);
            Assert.Equal((Near, 10f), (Session.Camera.Pivot, Session.Camera.Distance));
        }

        Run.PressWith(Key.LeftControl, Key.Comma);
        Run.Press(Key.F);
        Assert.Equal(Aside, Session.Camera.Pivot);
        Run.Press(Key.Down);
        Assert.Equal("far-above", Session.Selected);
    }

    [Fact]
    public void Keeps_the_mouse_from_the_scene_view_while_it_is_open()
    {
        var covered = _host.OnScreen(Near);
        var beside = _host.OnScreen(FarAbove);
        Run.Click("open-settings");
        var window = Run.FrameOf("settings-window");
        Assert.True(window.Contains(covered.X, covered.Y) && !window.Contains(beside.X, beside.Y));

        foreach (var place in new[] { covered, beside })
        {
            Run.Wheel(place, 2f);
            Assert.Equal(10f, Session.Camera.Distance);
        }

        Run.ClickAt(covered);
        Assert.Null(Session.Selected);
        Assert.True(Window.Open);

        // The click that closes the window is on a crate too, and is only for the window.
        Run.ClickAt(beside);
        Assert.False(Window.Open);
        Assert.Null(Session.Selected);

        Run.ClickAt(beside);
        Assert.Equal("far-above", Session.Selected);
        Run.Wheel(beside, 2f);
        Assert.True(Session.Camera.Distance < 10f, "The wheel should be the camera's again.");
    }

    [Fact]
    public void Changes_the_settings_the_scene_view_reads()
    {
        Assert.True(Run.Game.Viewport.Settings.ShowGrid);

        OpenSettings("scene-view");
        Run.ClickControl("Grid");

        Assert.False(Run.Game.Viewport.Settings.ShowGrid);
        Assert.Same(Settings.Values, Run.Game.Viewport.Settings);
    }

    [Fact]
    public void Puts_a_setting_back_with_a_right_click_and_leaves_the_camera_where_it_was()
    {
        OpenSettings("scene-view");
        Run.ClickControl("Grid");
        Assert.False(Run.Game.Viewport.Settings.ShowGrid);
        float yaw = Session.Camera.Yaw;

        // The right button turns the camera in the scene view, which the window lies over.
        Run.Drag(Run.Control("Grid").Frame.Middle, new Vector2(40f, 0f), MouseButton.Right);

        Assert.True(Run.Game.Viewport.Settings.ShowGrid);
        Assert.Equal(yaw, Session.Camera.Yaw);
        Assert.False(Run.Service<Input>().Mouse.Locked);
        Assert.True(Window.Open);
    }

    [Fact]
    public void Scrolls_a_long_hierarchy_as_far_as_the_scroll_speed_says()
    {
        var crates = Enumerable.Range(100, 120).Select(i => $"\"crate-{i}\": {{ \"transform\": {{ \"position\": [{i * 3}, 0, 0] }}, \"model\": \"models/crate.glb\" }}");
        using var host = SceneViewHost.StartEditor(yard: "{ \"entities\": { " + string.Join(", ", crates) + " } }");
        var run = host.Run;
        string row = HierarchyPanel.RowId("crate-115");

        float ScrollOne()
        {
            float before = run.FrameOf(row).Y;
            run.Wheel(run.FrameOf("hierarchy").Middle, -1f);
            return before - run.FrameOf(row).Y;
        }

        Assert.Equal(48f, ScrollOne(), 2);

        run.Game.Settings.Change(settings => settings.ScrollSpeed = 2.5f);
        run.Ticks(1);
        Assert.Equal(120f, ScrollOne(), 2);
    }

    [Fact]
    public void Draws_the_interface_at_the_scale_picked_in_the_window()
    {
        OpenSettings("interface");

        Run.ClickControl("Interface scale");
        Run.PickItem("150%");

        Assert.Equal(1.5f, Run.UiScale);
        Assert.Equal(Run.FrameOf("scene-view"), Run.Game.Viewport.Pane);
        Assert.True(Window.Open);
    }

    [Fact]
    public void Leaves_a_scale_set_elsewhere_until_the_setting_changes()
    {
        Run.UiScale = 2f;
        Run.Ticks(5);
        Settings.Change(settings => settings.ShowGrid = false);
        Run.Ticks(5);
        Assert.Equal(2f, Run.UiScale);

        Settings.Change(settings => settings.InterfaceScale = 1.25f);
        Run.Ticks(1);
        Assert.Equal(1.25f, Run.UiScale);
    }

    [Fact]
    public void Starts_the_next_run_with_what_was_changed_in_this_one()
    {
        OpenSettings("scene-view");
        Run.ClickControl("Grid");
        Settings.Change(settings => settings.InterfaceScale = 1.25f);
        Run.Press(Key.Escape);

        using var next = StartAgain();
        Assert.True(next.Game.Settings.Values is { ShowGrid: false, SunShadows: true });
        Assert.False(next.Game.Viewport.Settings.ShowGrid);
        Assert.Equal(1.25f, next.UiScale);
        Assert.False(next.Game.SettingsWindow.Open);
    }

    [Theory]
    [InlineData("the gear")]
    [InlineData("the close button")]
    [InlineData("a click beside it")]
    [InlineData("escape")]
    [InlineData("the shortcut")]
    public void Saves_a_change_when_the_window_closes_however_it_is_closed(string way)
    {
        Run.Click("open-settings");
        Settings.Change(settings => settings.InvertLook = true);

        Action close = way switch
        {
            "the gear" => () => Run.Click("open-settings"),
            "the close button" => () => Run.Click("settings-close"),
            "a click beside it" => () => Run.ClickAt(new Vector2(20f, 300f)),
            "escape" => () => Run.Press(Key.Escape),
            _ => () => Run.PressWith(Key.LeftControl, Key.Comma),
        };
        close();

        Assert.False(Window.Open);
        Assert.False(Settings.Unsaved);
        Assert.True(Saved().InvertLook);
    }

    [Fact]
    public void Saves_a_change_while_the_command_palette_is_open_over_the_window()
    {
        Run.Click("open-settings");
        Run.Press(Key.F1);

        Settings.Change(settings => settings.InvertLook = true);
        Run.Ticks(UntilSaved);

        Assert.True(Run.Game.Palette.Open);
        Assert.False(Settings.Unsaved);
        Assert.True(Saved().InvertLook);
    }

    [Fact]
    public void Keeps_a_change_when_the_editor_is_quit_with_the_window_open()
    {
        OpenSettings("scene-view");
        Run.ClickControl("Grid");
        Run.Ticks(UntilSaved);
        Assert.True(Window.Open);

        using var next = StartAgain();
        Assert.False(next.Game.Settings.Values.ShowGrid);
    }

    [Fact]
    public void Writes_nothing_when_nothing_was_changed()
    {
        OpenSettings("camera");
        Run.Ticks(UntilSaved);
        Run.Press(Key.Escape);
        Run.Ticks(UntilSaved);
        Run.Dispose();

        Assert.False(Directory.Exists(_folder.Root));
    }

    [Fact]
    public void Carries_on_when_a_save_fails_says_so_once_and_saves_when_it_can_again()
    {
        // A file where the folder should be, so there's nowhere to save to.
        File.WriteAllText(_folder.Root, "");
        var errors = Console.Error;
        var said = new StringWriter();
        Console.SetError(said);
        try
        {
            using var run = StartAgain();
            run.Click("open-settings");
            run.Game.Settings.Change(settings => settings.ShowGrid = false);
            run.Ticks(4 * UntilSaved);
            run.Press(Key.Escape);
            Assert.True(run.Game.Settings.Unsaved);
            Assert.False(run.Game.SettingsWindow.Open);

            File.Delete(_folder.Root);
            run.Click("open-settings");
            run.Press(Key.Escape);
            Assert.False(run.Game.Settings.Unsaved);
            Assert.False(Saved().ShowGrid);
        }
        finally
        {
            Console.SetError(errors);
        }

        // Tests that run at the same time write there too, so only the lines about this folder count.
        Assert.Single(said.ToString().Split('\n'), line => line.Contains(_folder.Root));
    }

    [Fact]
    public void Starts_with_the_whole_scene_in_view_at_the_field_of_view_that_was_kept()
    {
        _folder.WriteFile("EditorSettings.json", """{ "FieldOfView": 90 }""");
        var framed = _host.Project.Open();
        framed.Camera.FieldOfView = MathF.PI / 2f;
        framed.FrameSelection();

        // Something selected from the start is no reason to look at only that.
        var session = _host.Project.Open();
        session.Select("aside", reveal: true);
        using var run = StartAgain(session);

        Assert.Equal(MathF.PI / 2f, session.Camera.FieldOfView, 4);
        Assert.Equal(framed.Camera.Pivot, session.Camera.Pivot);
        Assert.Equal(framed.Camera.Distance, session.Camera.Distance, 3);
        Assert.Equal("aside", session.Selected);
    }
}
