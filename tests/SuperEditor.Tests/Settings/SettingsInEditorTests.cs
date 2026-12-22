using System.Numerics;
using Microsoft.Extensions.DependencyInjection;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Hierarchy;
using SuperEditor.Play;
using SuperEditor.Settings;

namespace SuperEditor.Tests.Settings;

/// <summary>The settings window in the editor itself: how it's opened, what it keeps the scene from, and what a setting changes.</summary>
public sealed class SettingsInEditorTests : IDisposable
{
    /// <summary>
    /// Crates in a row in front of the camera the tests set. The settings window covers the first two while it's open,
    /// and the last shows beside it.
    /// </summary>
    private const string Yard = """
        {
          "entities": {
            "near": { "transform": { "position": [0, 0, 0] }, "model": "models/crate.glb" },
            "aside": { "transform": { "position": [3, 0, 0] }, "model": "models/crate.glb" },
            "far-aside": { "transform": { "position": [4.8, 0, 0] }, "model": "models/crate.glb" },
          },
        }
        """;

    private static readonly Vector3 Near = new(0f, 0.5f, 0f);
    private static readonly Vector3 Aside = new(3f, 0.5f, 0f);
    private static readonly Vector3 FarAside = new(4.8f, 0.5f, 0f);

    /// <summary>More ticks than pass between two saves while the window is open.</summary>
    private const int UntilSaved = 40;

    private readonly TempProject _project = new();

    /// <summary>A person's own folder, which a test's runs share as the editor's runs do. It's there once something is saved.</summary>
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "super-editor-tests", Guid.NewGuid().ToString("N"));

    public SettingsInEditorTests() => _project.Write("yard", Yard);

    public void Dispose()
    {
        _project.Dispose();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
        else
        {
            // One test puts a file in its place, which is still there when that test fails.
            File.Delete(_folder);
        }
    }

    /// <summary>The project's scene, seen level with the crates' middles from ten units in front of the near one.</summary>
    private SceneSession Open()
    {
        var session = _project.Open();
        session.Camera.Pivot = Near;
        session.Camera.Yaw = 0f;
        session.Camera.Pitch = 0f;
        session.Camera.Distance = 10f;
        return session;
    }

    /// <summary>The editor with the settings kept in the test's own folder, as another start of the program finds them.</summary>
    private HeadlessRun<EditorGame> StartOnFolder(SceneSession? session = null)
    {
        var run = HeadlessGame.Create<EditorGame>(1, services => services
            .AddSingleton(session ?? Open())
            .AddSingleton(new GamePlay(null, null))
            .AddSingleton(new UserData(_folder)));
        run.Ticks(2);
        return run;
    }

    private static void Click(HeadlessRun<EditorGame> run, object id)
    {
        run.Input.Click(id);
        run.Ticks(3);
    }

    /// <summary>Clicks a place given in interface units, which the mouse has to be told in pixels.</summary>
    private static void ClickAt(HeadlessRun<EditorGame> run, Vector2 position)
    {
        run.Input.MoveMouse(position * run.UiScale);
        run.Ticks(1);
        run.Input.Press(MouseButton.Left);
        run.Ticks(3);
    }

    private static void Press(HeadlessRun<EditorGame> run, Key key)
    {
        run.Input.Press(key);
        run.Ticks(2);
    }

    private static void PressShortcut(HeadlessRun<EditorGame> run, Key control = Key.LeftControl)
    {
        run.Input.Hold(control);
        run.Ticks(1);
        run.Input.Press(Key.Comma);
        run.Ticks(2);
        run.Input.Release(control);
        run.Ticks(1);
    }

    /// <summary>Opens the window from the title bar on one of its pages.</summary>
    private static void OpenSettings(HeadlessRun<EditorGame> run, string page)
    {
        Click(run, "open-settings");
        Click(run, SettingsWindow.TabId(page));
    }

    /// <summary>Clicks the control of the setting with this label.</summary>
    private static void ClickControl(HeadlessRun<EditorGame> run, string label) =>
        ClickAt(run, Middle(run.Elements.Single(element => element.Role is UiRole.Switch or UiRole.Picker && element.Label == label).Frame));

    private static Vector2 Middle(UiRect frame) => new(frame.X + frame.Width / 2f, frame.Y + frame.Height / 2f);

    /// <summary>Where a point of the world shows in the window.</summary>
    private static Vector2 OnScreen(HeadlessRun<EditorGame> run, SceneSession session, Vector3 point)
    {
        var pane = run.FrameOf("scene-view");
        return new Vector2(pane.X, pane.Y) + session.Camera.Current.Pixel(point, new Vector2(pane.Width, pane.Height))!.Value;
    }

    [Fact]
    public void Opens_from_the_gear_over_the_hierarchy_and_the_scene_view_and_covers_neither_bar()
    {
        using var run = Editor.Start(Open());
        var hierarchy = run.FrameOf("hierarchy");
        var view = run.FrameOf("scene-view");
        Assert.False(run.Game.SettingsWindow.Open);

        Click(run, "open-settings");

        Assert.True(run.Game.SettingsWindow.Open);
        var scrim = run.FrameOf("settings-scrim");
        Assert.Equal(new UiRect(hierarchy.X, hierarchy.Y, view.Right - hierarchy.X, view.Bottom - hierarchy.Y), scrim);
        Assert.True(run.FrameOf("title-bar").Bottom <= scrim.Y, "The title bar should stay in reach.");
        Assert.True(scrim.Bottom <= run.FrameOf("status-bar").Y, "The status bar should stay in sight.");

        var window = run.FrameOf("settings-window");
        Assert.True(window.X > scrim.X && window.Y > scrim.Y && window.Right < scrim.Right && window.Bottom < scrim.Bottom);
        Assert.Equal(Middle(scrim), Middle(window));

        // It lies over them and takes no room of its own.
        Assert.Equal(hierarchy, run.FrameOf("hierarchy"));
        Assert.Equal(view, run.FrameOf("scene-view"));

        Click(run, "open-settings");
        Assert.False(run.Game.SettingsWindow.Open);
    }

    [Theory]
    [InlineData(Key.LeftControl)]
    [InlineData(Key.RightControl)]
    public void Opens_and_closes_with_control_and_comma(Key control)
    {
        using var run = Editor.Start(Open());

        Press(run, Key.Comma);
        Assert.False(run.Game.SettingsWindow.Open, "A comma alone is no shortcut.");

        PressShortcut(run, control);
        Assert.True(run.Game.SettingsWindow.Open);

        PressShortcut(run, control);
        Assert.False(run.Game.SettingsWindow.Open);
    }

    [Fact]
    public void Starts_open_on_the_page_it_is_told()
    {
        var window = new SettingsWindowState();
        window.Show("camera");
        using var run = HeadlessGame.Create<EditorGame>(1, services => services
            .AddSingleton(Open())
            .AddSingleton(new GamePlay(null, null))
            .AddSingleton(window));
        run.Ticks(2);

        Assert.Same(window, run.Game.SettingsWindow);
        Assert.True(run.Element(SettingsWindow.TabId("camera")).Checked);
    }

    [Fact]
    public void Closes_with_escape_and_leaves_the_selection_which_the_next_escape_clears()
    {
        var session = Open();
        using var run = Editor.Start(session);
        session.Select("aside");
        Click(run, "open-settings");

        Press(run, Key.Escape);
        Assert.False(run.Game.SettingsWindow.Open);
        Assert.Equal("aside", session.Selected);

        Press(run, Key.Escape);
        Assert.Null(session.Selected);
    }

    [Fact]
    public void Keeps_the_keys_from_the_hierarchy_and_the_camera_while_it_is_open()
    {
        var session = Open();
        using var run = Editor.Start(session);
        session.Select("aside");
        Click(run, "open-settings");

        foreach (var key in new[] { Key.Down, Key.Up, Key.Left, Key.Right, Key.F })
        {
            Press(run, key);
            Assert.Equal("aside", session.Selected);
            Assert.Equal((Near, 10f), (session.Camera.Pivot, session.Camera.Distance));
        }

        PressShortcut(run);
        Press(run, Key.F);
        Assert.Equal(Aside, session.Camera.Pivot);
        Press(run, Key.Down);
        Assert.Equal("far-aside", session.Selected);
    }

    [Fact]
    public void Keeps_the_mouse_from_the_scene_view_while_it_is_open()
    {
        var session = Open();
        using var run = Editor.Start(session);
        var covered = OnScreen(run, session, Near);
        var beside = OnScreen(run, session, FarAside);
        Click(run, "open-settings");
        var window = run.FrameOf("settings-window");
        Assert.True(window.Contains(covered.X, covered.Y) && !window.Contains(beside.X, beside.Y));

        foreach (var place in new[] { covered, beside })
        {
            run.Input.MoveMouse(place);
            run.Ticks(1);
            run.Input.Scroll(2f);
            run.Ticks(2);
            Assert.Equal(10f, session.Camera.Distance);
        }

        ClickAt(run, covered);
        Assert.Null(session.Selected);
        Assert.True(run.Game.SettingsWindow.Open);

        // The click that closes the window is on a crate too, and is only for the window.
        ClickAt(run, beside);
        Assert.False(run.Game.SettingsWindow.Open);
        Assert.Null(session.Selected);

        ClickAt(run, beside);
        Assert.Equal("far-aside", session.Selected);
        run.Input.Scroll(2f);
        run.Ticks(2);
        Assert.True(session.Camera.Distance < 10f, "The wheel should be the camera's again.");
    }

    [Fact]
    public void Changes_the_settings_the_scene_view_reads()
    {
        using var run = Editor.Start(Open());
        Assert.True(run.Game.Viewport.Settings.ShowGrid);

        OpenSettings(run, "scene-view");
        ClickControl(run, "Grid");

        Assert.False(run.Game.Viewport.Settings.ShowGrid);
        Assert.Same(run.Game.Settings.Values, run.Game.Viewport.Settings);
    }

    [Fact]
    public void Puts_a_setting_back_with_a_right_click_and_leaves_the_camera_where_it_was()
    {
        var session = Open();
        using var run = Editor.Start(session);
        OpenSettings(run, "scene-view");
        ClickControl(run, "Grid");
        Assert.False(run.Game.Viewport.Settings.ShowGrid);
        float yaw = session.Camera.Yaw;

        // The right button turns the camera in the scene view, which the window lies over.
        var grid = Middle(run.Elements.Single(element => element.Role == UiRole.Switch && element.Label == "Grid").Frame);
        run.Input.MoveMouse(grid * run.UiScale);
        run.Ticks(1);
        run.Input.Hold(MouseButton.Right);
        run.Ticks(1);
        run.Input.MoveMouse((grid + new Vector2(40f, 0f)) * run.UiScale);
        run.Ticks(2);
        run.Input.Release(MouseButton.Right);
        run.Ticks(3);

        Assert.True(run.Game.Viewport.Settings.ShowGrid);
        Assert.Equal(yaw, session.Camera.Yaw);
        Assert.False(run.Service<Input>().Mouse.Locked);
        Assert.True(run.Game.SettingsWindow.Open);
    }

    [Fact]
    public void Scrolls_a_long_hierarchy_as_far_as_the_scroll_speed_says()
    {
        var crates = Enumerable.Range(100, 120).Select(i => $"\"crate-{i}\": {{ \"transform\": {{ \"position\": [{i * 3}, 0, 0] }}, \"model\": \"models/crate.glb\" }}");
        _project.Write("yard", "{ \"entities\": { " + string.Join(", ", crates) + " } }");
        using var run = Editor.Start(_project.Open());
        string row = HierarchyPanel.RowId("crate-115");
        run.Input.MoveMouse(Middle(run.FrameOf("hierarchy")));
        run.Ticks(1);

        float ScrollOne()
        {
            float before = run.FrameOf(row).Y;
            run.Input.Scroll(-1f);
            run.Ticks(3);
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
        using var run = Editor.Start(Open());
        OpenSettings(run, "interface");

        ClickControl(run, "Interface scale");
        ClickAt(run, Middle(run.Elements.Single(element => element.Role == UiRole.MenuItem && element.Label == "150%").Frame));

        Assert.Equal(1.5f, run.UiScale);
        Assert.Equal(run.FrameOf("scene-view"), run.Game.Viewport.Pane);
        Assert.True(run.Game.SettingsWindow.Open);
    }

    [Fact]
    public void Leaves_a_scale_set_elsewhere_until_the_setting_changes()
    {
        using var run = Editor.Start(Open());

        run.UiScale = 2f;
        run.Ticks(5);
        run.Game.Settings.Change(settings => settings.ShowGrid = false);
        run.Ticks(5);
        Assert.Equal(2f, run.UiScale);

        run.Game.Settings.Change(settings => settings.InterfaceScale = 1.25f);
        run.Ticks(1);
        Assert.Equal(1.25f, run.UiScale);
    }

    [Fact]
    public void Starts_the_next_run_with_what_was_changed_in_this_one()
    {
        using (var run = StartOnFolder())
        {
            OpenSettings(run, "scene-view");
            ClickControl(run, "Grid");
            run.Game.Settings.Change(settings => settings.InterfaceScale = 1.25f);
            Press(run, Key.Escape);
        }

        using var next = StartOnFolder();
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
        using var run = StartOnFolder();
        Click(run, "open-settings");
        run.Game.Settings.Change(settings => settings.InvertLook = true);

        switch (way)
        {
            case "the gear":
                Click(run, "open-settings");
                break;
            case "the close button":
                Click(run, "settings-close");
                break;
            case "a click beside it":
                ClickAt(run, new Vector2(20f, 300f));
                break;
            case "escape":
                Press(run, Key.Escape);
                break;
            default:
                PressShortcut(run);
                break;
        }

        Assert.False(run.Game.SettingsWindow.Open);
        Assert.False(run.Game.Settings.Unsaved);
        Assert.True(new UserData(_folder).Get<EditorSettings>().InvertLook);
    }

    [Fact]
    public void Keeps_a_change_when_the_editor_is_quit_with_the_window_open()
    {
        using (var run = StartOnFolder())
        {
            OpenSettings(run, "scene-view");
            ClickControl(run, "Grid");
            run.Ticks(UntilSaved);
            Assert.True(run.Game.SettingsWindow.Open);
        }

        using var next = StartOnFolder();
        Assert.False(next.Game.Settings.Values.ShowGrid);
    }

    [Fact]
    public void Writes_nothing_when_nothing_was_changed()
    {
        using (var run = StartOnFolder())
        {
            OpenSettings(run, "camera");
            run.Ticks(UntilSaved);
            Press(run, Key.Escape);
            run.Ticks(UntilSaved);
        }

        Assert.False(Directory.Exists(_folder));
    }

    [Fact]
    public void Carries_on_when_a_save_fails_says_so_once_and_saves_when_it_can_again()
    {
        // A file where the folder should be, so there's nowhere to save to.
        File.WriteAllText(_folder, "");
        var errors = Console.Error;
        var said = new StringWriter();
        Console.SetError(said);
        try
        {
            using var run = StartOnFolder();
            Click(run, "open-settings");
            run.Game.Settings.Change(settings => settings.ShowGrid = false);
            run.Ticks(4 * UntilSaved);
            Press(run, Key.Escape);
            Assert.True(run.Game.Settings.Unsaved);
            Assert.False(run.Game.SettingsWindow.Open);

            File.Delete(_folder);
            Click(run, "open-settings");
            Press(run, Key.Escape);
            Assert.False(run.Game.Settings.Unsaved);
            Assert.False(new UserData(_folder).Get<EditorSettings>().ShowGrid);
        }
        finally
        {
            Console.SetError(errors);
        }

        // Tests that run at the same time write there too, so only the lines about this folder count.
        Assert.Single(said.ToString().Split('\n'), line => line.Contains(_folder));
    }

    [Fact]
    public void Starts_with_the_whole_scene_in_view_at_the_field_of_view_that_was_kept()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "EditorSettings.json"), """{ "FieldOfView": 90 }""");
        var framed = _project.Open();
        framed.Camera.FieldOfView = MathF.PI / 2f;
        framed.FrameSelection();

        // Something selected from the start is no reason to look at only that.
        var session = _project.Open();
        session.Select("aside", reveal: true);
        using var run = StartOnFolder(session);

        Assert.Equal(MathF.PI / 2f, session.Camera.FieldOfView, 4);
        Assert.Equal(framed.Camera.Pivot, session.Camera.Pivot);
        Assert.Equal(framed.Camera.Distance, session.Camera.Distance, 3);
        Assert.Equal("aside", session.Selected);
    }
}
