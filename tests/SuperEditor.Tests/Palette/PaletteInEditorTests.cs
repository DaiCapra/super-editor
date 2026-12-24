using System.Numerics;
using Super;
using Super.Testing;
using SuperEditor.Palette;
using SuperEditor.Tests.Commands;
using SuperEditor.Tests.Properties;
using SuperEditor.Tests.Records;
using SuperEditor.Tests.SceneView;

namespace SuperEditor.Tests.Palette;

/// <summary>The command palette in the editor itself: what opens and closes it, what it keeps from the rest, and what it runs.</summary>
public sealed class PaletteInEditorTests : IDisposable
{
    /// <summary>
    /// Crates in front of the camera the tests set. The palette covers the high one while it's open, and the low one
    /// shows under it.
    /// </summary>
    private const string Yard = """
        {
          "entities": {
            "high": { "transform": { "position": [0, 2.5, 0] }, "model": "models/crate.glb" },
            "low": { "transform": { "position": [0, -4, 0] }, "model": "models/crate.glb" },
            "aside": { "transform": { "position": [30, 0, 0] }, "model": "models/crate.glb" },
          },
        }
        """;

    /// <summary>A command on the sample project that changes its scene.</summary>
    private const string Set = "scene set crypt door/handle transform.position [1, 0, 2]";

    private static readonly Vector3 Pivot = new(0f, 0.5f, 0f);
    private static readonly Vector3 High = new(0f, 3f, 0f);
    private static readonly Vector3 Low = new(0f, -3.5f, 0f);

    /// <summary>The editor on the yard, with a crate selected that's nowhere in sight.</summary>
    private readonly SceneViewHost<EditorGame> _host = SceneViewHost.StartEditor("aside", new NotingRunner(), Yard);

    private HeadlessRun<EditorGame> Run => _host.Run;

    private SceneSession Session => _host.Session;

    private CommandPaletteState Palette => _host.Game.Palette;

    public void Dispose() => _host.Dispose();

    /// <summary>What the palette's box has in it, as a person sees it.</summary>
    private static string Box(HeadlessRun<EditorGame> run) => run.Element(CommandPalette.FieldId).Value!;

    private void AssertLooksAsBefore()
    {
        Assert.Equal("aside", Session.Selected);
        Assert.Equal((Pivot, 10f), (Session.Camera.Pivot, Session.Camera.Distance));
    }

    [Theory]
    [InlineData(Key.LeftControl)]
    [InlineData(Key.RightControl)]
    public void Opens_and_closes_with_control_and_p(Key control)
    {
        Run.Press(Key.P);
        Assert.False(Palette.Open, "P alone is no shortcut.");
        Assert.False(Run.Has(CommandPalette.PanelId));

        Run.PressWith(control, Key.P);
        Assert.True(Palette.Open);
        Assert.True(Run.Has(CommandPalette.PanelId));
        Assert.True(Run.Element(CommandPalette.FieldId).Focused);

        Run.PressWith(control, Key.P);
        Assert.False(Palette.Open);
        Assert.False(Run.Has(CommandPalette.PanelId));
    }

    [Fact]
    public void Opens_and_closes_with_f1_and_has_an_empty_box_each_time()
    {
        Run.Press(Key.F1);
        Assert.True(Palette.Open);
        Run.Type("undo");
        Assert.Equal("undo", Box(Run));

        Run.Press(Key.F1);
        Assert.False(Palette.Open);

        Run.Press(Key.F1);
        Assert.Equal("", Box(Run));
        Assert.True(Run.Element(CommandPalette.FieldId).Focused);
    }

    [Fact]
    public void Starts_open_when_it_is_given_a_state_that_is()
    {
        var palette = new CommandPaletteState();
        palette.Show("scene set");
        using var run = Editor.Start(palette: palette);

        Assert.Same(palette, run.Game.Palette);
        Assert.Equal("scene set", Box(run));
        Assert.True(run.Element(CommandPalette.FieldId).Focused);
    }

    [Fact]
    public void Opens_centred_under_the_title_bar_and_moves_nothing_else()
    {
        string[] parts = ["title-bar", "hierarchy", "scene-view", "properties", "status-bar"];
        var before = parts.Select(part => Run.FrameOf(part)).ToArray();

        Run.Press(Key.F1);
        Run.Ticks(20);

        var panel = Run.FrameOf(CommandPalette.PanelId);
        Assert.Equal(Run.ScreenSize.X / 2f, panel.Middle.X, 1f);
        Assert.InRange(panel.Y, Run.FrameOf("title-bar").Bottom, Run.FrameOf("title-bar").Bottom + 40f);
        Assert.Equal(before, parts.Select(part => Run.FrameOf(part)));

        Run.Press(Key.Escape);
        Assert.Equal(before, parts.Select(part => Run.FrameOf(part)));
    }

    [Fact]
    public void Opens_with_f1_from_a_field_of_the_properties_which_has_the_keyboard_again_after()
    {
        const string X = "transform.position.x";
        using var host = PropertiesHost.Noting("door/handle");
        host.Click("edit:" + X);

        // The field keeps Ctrl+P, as it does any other shortcut with a letter.
        host.PressWithControl(Key.P);
        Assert.False(host.Game.Palette.Open);

        host.Press(Key.F1);
        Assert.True(host.Game.Palette.Open);
        Assert.True(host.Run.Element(CommandPalette.FieldId).Focused);
        host.Type("7");
        Assert.Equal("7", Box(host.Run));

        host.Press(Key.Escape);
        Assert.False(host.Game.Palette.Open);
        Assert.True(host.Run.Element("edit:" + X).Focused);
        Assert.Equal("door/handle", host.Session.Selected);

        host.Type("5");
        Assert.Equal("0.555", host.Value(X));
        Assert.Empty(host.Commands.Lines);
    }

    [Fact]
    public void Typing_in_it_leaves_the_camera_and_the_selection_alone()
    {
        Run.Press(Key.F1);

        // A keyboard sends the key and the character both.
        foreach (var key in new[] { Key.W, Key.A, Key.S, Key.D, Key.F, Key.Z, Key.Y, Key.P })
        {
            Run.Input.Type(key.ToString().ToLowerInvariant());
            Run.Press(key);
        }

        Assert.Equal("wasdfzyp", Box(Run));
        foreach (var key in new[] { Key.F, Key.Down, Key.Up, Key.Left, Key.Right })
        {
            Run.Press(key);
            AssertLooksAsBefore();
        }

        Assert.True(Palette.Open);

        // The same key is the scene view's again once it's closed.
        Run.Press(Key.Escape);
        AssertLooksAsBefore();
        Run.Press(Key.F);
        Assert.NotEqual(Pivot, Session.Camera.Pivot);
    }

    [Fact]
    public void Closes_with_escape_and_leaves_the_selection_which_the_next_escape_clears()
    {
        Run.Press(Key.F1);
        Run.Type("undo");

        Run.Press(Key.Escape);
        Assert.False(Palette.Open);
        Assert.Equal("aside", Session.Selected);

        Run.Press(Key.Escape);
        Assert.Null(Session.Selected);
    }

    [Fact]
    public void Up_and_down_move_the_highlight_and_not_the_hierarchy()
    {
        Run.Press(Key.F1);
        Assert.Equal(0, Palette.Highlighted);

        Run.Press(Key.Down);
        Assert.Equal(1, Palette.Highlighted);
        Run.Press(Key.Down);
        Assert.Equal(2, Palette.Highlighted);
        Run.Press(Key.Up);
        Assert.Equal(1, Palette.Highlighted);
        Assert.Equal("aside", Session.Selected);

        // Closed, the same key is the hierarchy's again.
        Run.Press(Key.Escape, Key.Down);
        Assert.Equal("high", Session.Selected);
    }

    [Fact]
    public void Enter_on_undo_takes_back_the_last_command_and_does_nothing_else()
    {
        using var host = RecordHost.Start();
        host.Session.Select("door/handle");
        var before = host.Project.Files();
        host.Game.Commands.Does(Set);
        Assert.NotEqual(before, host.Project.Files());
        var pivot = host.Session.Camera.Pivot;

        host.Press(Key.F1);
        host.Type("undo");
        host.Press(Key.Enter);

        Assert.Equal(before, host.Project.Files());
        Assert.Equal(2, host.Game.Commands.Revision);
        Assert.False(host.Game.Palette.Open);
        Assert.False(host.Has(CommandPalette.PanelId));
        Assert.Equal("door/handle", host.Session.Selected);
        Assert.Equal(pivot, host.Session.Camera.Pivot);
    }

    [Fact]
    public void A_key_pressed_in_the_same_tick_as_the_enter_that_closes_it_does_nothing()
    {
        Run.Press(Key.F1);
        Run.Type("undo");

        Run.Input.Press(Key.Enter);
        Run.Press(Key.F);

        Assert.Equal(["undo"], _host.Commands.Lines);
        Assert.False(Palette.Open);
        AssertLooksAsBefore();
    }

    [Fact]
    public void Enter_picks_the_row_the_arrows_went_to()
    {
        Run.Press(Key.F1, Key.Up, Key.Enter);

        Assert.Equal(["redo"], _host.Commands.Lines);
        Assert.False(Palette.Open);
    }

    [Fact]
    public void A_command_with_arguments_is_put_in_the_box_and_run_with_what_is_typed_after_it()
    {
        using var host = RecordHost.Start();
        host.Press(Key.F1);
        string file = host.Project.FileOf("crypt");
        string before = File.ReadAllText(file);

        host.Type("scene set");
        host.Press(Key.Enter);
        Assert.Equal("scene set ", Box(host.Run));
        Assert.True(host.Run.Element(CommandPalette.FieldId).Focused);
        Assert.Equal(before, File.ReadAllText(file));

        host.Type("crypt door/handle transform.position [1, 0, 2]");
        host.Press(Key.Enter);

        Assert.Equal(before.Replace("[0.55, 1.1, 0.12]", "[1, 0, 2]"), File.ReadAllText(file));
        Assert.NotEqual(before, File.ReadAllText(file));
        Assert.False(host.Game.Palette.Open);
    }

    [Fact]
    public void Stays_open_with_the_reason_when_the_command_is_refused_and_can_be_put_right()
    {
        using var host = RecordHost.Start();
        var before = host.Project.Files();
        host.Press(Key.F1);

        host.Type("scene set crypt door/hand transform.position [1, 0, 2]");
        host.Press(Key.Enter);

        Assert.True(host.Game.Palette.Open);
        Assert.Equal(host.Game.Commands.Last!.Text, host.Game.Palette.Refusal);
        Assert.True(host.Has(CommandPalette.RefusalId));
        Assert.True(host.Run.Element(CommandPalette.FieldId).Focused);
        Assert.Equal(before, host.Project.Files());

        host.Type(" ");
        Assert.Null(host.Game.Palette.Refusal);
        Assert.False(host.Has(CommandPalette.RefusalId));
    }

    [Fact]
    public void Undo_and_redo_wait_until_it_is_closed()
    {
        using var host = RecordHost.Start();
        var before = host.Project.Files();
        host.Game.Commands.Does(Set);
        var changed = host.Project.Files();

        host.Press(Key.F1);
        host.PressWithControl(Key.Z);
        host.PressWithControl(Key.Y);
        Assert.Equal(changed, host.Project.Files());
        Assert.Equal(1, host.Game.Commands.Revision);

        host.Press(Key.Escape);
        host.PressWithControl(Key.Z);
        Assert.Equal(before, host.Project.Files());
    }

    [Fact]
    public void A_click_beside_it_closes_it_and_picks_nothing_in_the_scene()
    {
        Run.Press(Key.F1);
        var low = _host.OnScreen(Low);
        Assert.False(Run.FrameOf(CommandPalette.PanelId).Contains(low.X, low.Y));
        Assert.True(Run.FrameOf("scene-view").Contains(low.X, low.Y));

        Run.ClickAt(low);
        Assert.False(Palette.Open);
        AssertLooksAsBefore();

        Run.ClickAt(low);
        Assert.Equal("low", Session.Selected);
    }

    [Fact]
    public void A_click_that_is_held_beside_it_picks_nothing_either()
    {
        _host.MoveTo(Low);
        Run.Press(Key.F1);

        Run.HoldAt(_host.OnScreen(Low));
        Run.Ticks(5);
        Run.LetGo();

        Assert.False(Palette.Open);
        AssertLooksAsBefore();
    }

    [Theory]
    [InlineData(Key.Down, 1)]
    [InlineData(Key.Up, -1)]
    public void A_held_arrow_moves_on_after_a_moment_and_stops_when_it_is_let_go(Key arrow, int way)
    {
        Run.Press(Key.F1);
        var palette = Palette;
        int count = palette.Matches.Count;

        // A tick here is a thirtieth of a second.
        Run.Input.Hold(arrow);
        Run.Ticks(10);
        Assert.Equal(1, palette.Steps);

        Run.Ticks(10);
        int steps = palette.Steps;
        Assert.InRange(steps, 4, 8);
        Assert.Equal(((way * steps % count) + count) % count, palette.Highlighted);

        Run.Input.Release(arrow);
        Run.Ticks(40);
        Assert.Equal(steps, palette.Steps);
    }

    [Fact]
    public void An_arrow_held_since_before_it_opened_moves_nothing_in_it()
    {
        Run.Input.Hold(Key.Down);
        Run.Ticks(2);

        Run.Press(Key.F1);
        Run.Ticks(60);

        Assert.True(Palette.Open);
        Assert.Equal(0, Palette.Steps);
    }

    [Fact]
    public void The_mouse_over_it_is_not_the_scene_views()
    {
        Run.Press(Key.F1);
        var high = _host.OnScreen(High);
        Assert.True(Run.FrameOf(CommandPalette.PanelId).Contains(high.X, high.Y));

        Run.Wheel(high, 2f);
        AssertLooksAsBefore();

        Run.Type("undo");
        Run.Click(CommandPalette.RowId("undo"));
        Assert.Equal(["undo"], _host.Commands.Lines);
        Assert.False(Palette.Open);
        AssertLooksAsBefore();
    }

    [Fact]
    public void Over_the_settings_window_escape_closes_the_palette_first_and_the_window_next()
    {
        Run.Click("open-settings");

        Run.Press(Key.F1);
        Assert.True(Palette.Open);
        Assert.True(Run.Element(CommandPalette.FieldId).Focused);

        // The settings window's own shortcut isn't its own while the palette is over it.
        Run.PressWith(Key.LeftControl, Key.Comma);
        Assert.True(Run.Game.SettingsWindow.Open);

        Run.Press(Key.Escape);
        Assert.False(Palette.Open);
        Assert.True(Run.Game.SettingsWindow.Open);
        Assert.Equal("aside", Session.Selected);

        Run.Press(Key.Escape);
        Assert.False(Run.Game.SettingsWindow.Open);
        Assert.Equal("aside", Session.Selected);
    }
}
