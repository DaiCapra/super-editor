using System.Numerics;
using Microsoft.Extensions.DependencyInjection;
using Super;
using Super.Testing;
using SuperEditor.Palette;
using SuperEditor.Play;
using SuperEditor.Settings;
using SuperEditor.Tests.Commands;
using SuperEditor.Tests.Properties;
using static SuperEditor.Tests.RunHelp;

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

    /// <summary>More ticks than pass between two saves while the settings window is open.</summary>
    private const int UntilSaved = 40;

    private static readonly Vector3 Pivot = new(0f, 0.5f, 0f);
    private static readonly Vector3 High = new(0f, 3f, 0f);
    private static readonly Vector3 Low = new(0f, -3.5f, 0f);

    private readonly TempProject _yard = TempProject.With(("yard", Yard));
    private readonly TempProject _sample = CommandProject.Sample();
    private readonly TempFolder _userFolder = new();

    public void Dispose()
    {
        _yard.Dispose();
        _sample.Dispose();
        _userFolder.Dispose();
    }

    /// <summary>The yard, seen level from ten units in front of it, with a crate selected that's nowhere in sight.</summary>
    private SceneSession Open()
    {
        var session = _yard.Open();
        LookAt(session, Pivot, 10f);
        session.Select("aside");
        return session;
    }

    private static void Press(HeadlessRun<EditorGame> run, Key key)
    {
        run.Input.Press(key);
        run.Ticks(3);
    }

    private static void PressWith(HeadlessRun<EditorGame> run, Key held, Key key)
    {
        run.Input.Hold(held);
        run.Ticks(1);
        run.Input.Press(key);
        run.Ticks(2);
        run.Input.Release(held);
        run.Ticks(1);
    }

    /// <summary>Types a letter as a keyboard does, which sends the key and the character both.</summary>
    private static void PressLetter(HeadlessRun<EditorGame> run, Key key)
    {
        run.Input.Type(key.ToString().ToLowerInvariant());
        Press(run, key);
    }

    private static void Type(HeadlessRun<EditorGame> run, string text)
    {
        run.Input.Type(text);
        run.Ticks(3);
    }

    /// <summary>What the palette's box has in it, as a person sees it.</summary>
    private static string Box(HeadlessRun<EditorGame> run) => run.Element(CommandPalette.FieldId).Value!;

    private static void AssertLooksAsBefore(SceneSession session)
    {
        Assert.Equal("aside", session.Selected);
        Assert.Equal((Pivot, 10f), (session.Camera.Pivot, session.Camera.Distance));
    }

    [Theory]
    [InlineData(Key.LeftControl)]
    [InlineData(Key.RightControl)]
    public void Opens_and_closes_with_control_and_p(Key control)
    {
        using var run = Editor.Start(Open());

        Press(run, Key.P);
        Assert.False(run.Game.Palette.Open, "P alone is no shortcut.");
        Assert.False(Has(run, CommandPalette.PanelId));

        PressWith(run, control, Key.P);
        Assert.True(run.Game.Palette.Open);
        Assert.True(Has(run, CommandPalette.PanelId));
        Assert.True(run.Element(CommandPalette.FieldId).Focused);

        PressWith(run, control, Key.P);
        Assert.False(run.Game.Palette.Open);
        Assert.False(Has(run, CommandPalette.PanelId));
    }

    [Fact]
    public void Opens_and_closes_with_f1_and_has_an_empty_box_each_time()
    {
        using var run = Editor.Start(Open());

        Press(run, Key.F1);
        Assert.True(run.Game.Palette.Open);
        Type(run, "undo");
        Assert.Equal("undo", Box(run));

        Press(run, Key.F1);
        Assert.False(run.Game.Palette.Open);

        Press(run, Key.F1);
        Assert.Equal("", Box(run));
    }

    [Fact]
    public void Starts_open_when_it_is_given_a_state_that_is()
    {
        var palette = new CommandPaletteState();
        palette.Show("scene set");
        using var run = Editor.Start(Open(), palette: palette);

        Assert.Same(palette, run.Game.Palette);
        Assert.Equal("scene set", Box(run));
        Assert.True(run.Element(CommandPalette.FieldId).Focused);
    }

    [Fact]
    public void Opens_centred_under_the_title_bar_and_moves_nothing_else()
    {
        string[] parts = ["title-bar", "hierarchy", "scene-view", "properties", "status-bar"];
        using var run = Editor.Start(Open());
        var before = parts.Select(part => run.FrameOf(part)).ToArray();

        Press(run, Key.F1);
        run.Ticks(20);

        var panel = run.FrameOf(CommandPalette.PanelId);
        Assert.Equal(run.ScreenSize.X / 2f, Middle(panel).X, 1f);
        Assert.InRange(panel.Y, run.FrameOf("title-bar").Bottom, run.FrameOf("title-bar").Bottom + 40f);
        Assert.Equal(before, parts.Select(part => run.FrameOf(part)));

        Press(run, Key.Escape);
        Assert.Equal(before, parts.Select(part => run.FrameOf(part)));
    }

    [Fact]
    public void Opens_with_f1_from_a_field_of_the_properties_which_has_the_keyboard_again_after()
    {
        const string X = "edit:transform.position.x";
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);
        host.Click(X);

        // The field keeps Ctrl+P, as it does any other shortcut with a letter.
        host.PressWithControl(Key.P);
        Assert.False(host.Run.Game.Palette.Open);

        host.Press(Key.F1);
        Assert.True(host.Run.Game.Palette.Open);
        Assert.True(host.Run.Element(CommandPalette.FieldId).Focused);
        Type(host.Run, "7");
        Assert.Equal("7", Box(host.Run));

        host.Press(Key.Escape);
        Assert.False(host.Run.Game.Palette.Open);
        Assert.True(host.Run.Element(X).Focused);
        Assert.Equal("door/handle", host.Session.Selected);

        Type(host.Run, "5");
        Assert.Equal("0.555", host.Value(X));
        Assert.Empty(commands.Lines);
    }

    [Fact]
    public void Typing_in_it_leaves_the_camera_and_the_selection_alone()
    {
        var session = Open();
        using var run = Editor.Start(session);
        Press(run, Key.F1);

        foreach (var key in new[] { Key.W, Key.A, Key.S, Key.D, Key.F, Key.Z, Key.Y, Key.P })
        {
            PressLetter(run, key);
        }

        Assert.Equal("wasdfzyp", Box(run));
        foreach (var key in new[] { Key.F, Key.Down, Key.Up, Key.Left, Key.Right })
        {
            Press(run, key);
            AssertLooksAsBefore(session);
        }

        Assert.True(run.Game.Palette.Open);

        // The same key is the scene view's again once it's closed.
        Press(run, Key.Escape);
        AssertLooksAsBefore(session);
        Press(run, Key.F);
        Assert.NotEqual(Pivot, session.Camera.Pivot);
    }

    [Fact]
    public void Closes_with_escape_and_leaves_the_selection_which_the_next_escape_clears()
    {
        var session = Open();
        using var run = Editor.Start(session);
        Press(run, Key.F1);
        Type(run, "undo");

        Press(run, Key.Escape);
        Assert.False(run.Game.Palette.Open);
        Assert.Equal("aside", session.Selected);

        Press(run, Key.Escape);
        Assert.Null(session.Selected);
    }

    [Fact]
    public void Up_and_down_move_the_highlight_and_not_the_hierarchy()
    {
        var session = Open();
        using var run = Editor.Start(session);
        Press(run, Key.F1);
        Assert.Equal(0, run.Game.Palette.Highlighted);

        Press(run, Key.Down);
        Assert.Equal(1, run.Game.Palette.Highlighted);
        Press(run, Key.Down);
        Assert.Equal(2, run.Game.Palette.Highlighted);
        Press(run, Key.Up);
        Assert.Equal(1, run.Game.Palette.Highlighted);
        Assert.Equal("aside", session.Selected);

        // Closed, the same key is the hierarchy's again.
        Press(run, Key.Escape);
        Press(run, Key.Down);
        Assert.Equal("high", session.Selected);
    }

    [Fact]
    public void Enter_on_undo_takes_back_the_last_command_and_does_nothing_else()
    {
        var session = _sample.Open();
        session.Select("door/handle");
        using var run = Editor.Start(session);
        var before = _sample.Files();
        run.Game.Commands.Does(Set);
        Assert.NotEqual(before, _sample.Files());
        var pivot = session.Camera.Pivot;

        Press(run, Key.F1);
        Type(run, "undo");
        Press(run, Key.Enter);

        Assert.Equal(before, _sample.Files());
        Assert.Equal(2, run.Game.Commands.Revision);
        Assert.False(run.Game.Palette.Open);
        Assert.False(Has(run, CommandPalette.PanelId));
        Assert.Equal("door/handle", session.Selected);
        Assert.Equal(pivot, session.Camera.Pivot);
    }

    [Fact]
    public void A_key_pressed_in_the_same_tick_as_the_enter_that_closes_it_does_nothing()
    {
        var session = Open();
        var commands = new NotingRunner();
        using var run = Editor.Start(session, commands: commands);
        Press(run, Key.F1);
        Type(run, "undo");

        run.Input.Press(Key.Enter);
        Press(run, Key.F);

        Assert.Equal(["undo"], commands.Lines);
        Assert.False(run.Game.Palette.Open);
        AssertLooksAsBefore(session);
    }

    [Fact]
    public void Enter_picks_the_row_the_arrows_went_to()
    {
        var commands = new NotingRunner();
        using var run = Editor.Start(Open(), commands: commands);

        Press(run, Key.F1);
        Press(run, Key.Up);
        Press(run, Key.Enter);

        Assert.Equal(["redo"], commands.Lines);
        Assert.False(run.Game.Palette.Open);
    }

    [Fact]
    public void A_command_with_arguments_is_put_in_the_box_and_run_with_what_is_typed_after_it()
    {
        using var run = Editor.Start(_sample.Open());
        string file = _sample.FileOf("crypt");
        string before = File.ReadAllText(file);

        Press(run, Key.F1);
        Type(run, "scene set");
        Press(run, Key.Enter);
        Assert.Equal("scene set ", Box(run));
        Assert.True(run.Element(CommandPalette.FieldId).Focused);
        Assert.Equal(before, File.ReadAllText(file));

        Type(run, "crypt door/handle transform.position [1, 0, 2]");
        Press(run, Key.Enter);

        Assert.Equal(before.Replace("[0.55, 1.1, 0.12]", "[1, 0, 2]"), File.ReadAllText(file));
        Assert.NotEqual(before, File.ReadAllText(file));
        Assert.False(run.Game.Palette.Open);
    }

    [Fact]
    public void Stays_open_with_the_reason_when_the_command_is_refused_and_can_be_put_right()
    {
        var before = _sample.Files();
        using var run = Editor.Start(_sample.Open());

        Press(run, Key.F1);
        Type(run, "scene set crypt door/hand transform.position [1, 0, 2]");
        Press(run, Key.Enter);

        Assert.True(run.Game.Palette.Open);
        Assert.Equal(run.Game.Commands.Last!.Text, run.Game.Palette.Refusal);
        Assert.True(Has(run, CommandPalette.RefusalId));
        Assert.True(run.Element(CommandPalette.FieldId).Focused);
        Assert.Equal(before, _sample.Files());

        Type(run, " ");
        Assert.Null(run.Game.Palette.Refusal);
        Assert.False(Has(run, CommandPalette.RefusalId));
    }

    [Fact]
    public void Undo_and_redo_wait_until_it_is_closed()
    {
        using var run = Editor.Start(_sample.Open());
        var before = _sample.Files();
        run.Game.Commands.Does(Set);
        var changed = _sample.Files();

        Press(run, Key.F1);
        PressWith(run, Key.LeftControl, Key.Z);
        PressWith(run, Key.LeftControl, Key.Y);
        Assert.Equal(changed, _sample.Files());
        Assert.Equal(1, run.Game.Commands.Revision);

        Press(run, Key.Escape);
        PressWith(run, Key.LeftControl, Key.Z);
        Assert.Equal(before, _sample.Files());
    }

    [Fact]
    public void A_click_beside_it_closes_it_and_picks_nothing_in_the_scene()
    {
        var session = Open();
        using var run = Editor.Start(session);
        var low = OnScreen(run, session, Low);
        Press(run, Key.F1);
        Assert.False(run.FrameOf(CommandPalette.PanelId).Contains(low.X, low.Y));
        Assert.True(run.FrameOf("scene-view").Contains(low.X, low.Y));

        ClickAt(run, low);
        Assert.False(run.Game.Palette.Open);
        AssertLooksAsBefore(session);

        ClickAt(run, low);
        Assert.Equal("low", session.Selected);
    }

    [Fact]
    public void A_click_that_is_held_beside_it_picks_nothing_either()
    {
        var session = Open();
        using var run = Editor.Start(session);
        run.Input.MoveMouse(OnScreen(run, session, Low));
        Press(run, Key.F1);

        run.Input.Hold(MouseButton.Left);
        run.Ticks(5);
        run.Input.Release(MouseButton.Left);
        run.Ticks(3);

        Assert.False(run.Game.Palette.Open);
        AssertLooksAsBefore(session);
    }

    [Theory]
    [InlineData(Key.Down, 1)]
    [InlineData(Key.Up, -1)]
    public void A_held_arrow_moves_on_after_a_moment_and_stops_when_it_is_let_go(Key arrow, int way)
    {
        using var run = Editor.Start(Open());
        Press(run, Key.F1);
        var palette = run.Game.Palette;
        int count = palette.Matches.Count;

        // A tick here is a thirtieth of a second.
        run.Input.Hold(arrow);
        run.Ticks(10);
        Assert.Equal(1, palette.Steps);

        run.Ticks(10);
        int steps = palette.Steps;
        Assert.InRange(steps, 4, 8);
        Assert.Equal(((way * steps % count) + count) % count, palette.Highlighted);

        run.Input.Release(arrow);
        run.Ticks(40);
        Assert.Equal(steps, palette.Steps);
    }

    [Fact]
    public void An_arrow_held_since_before_it_opened_moves_nothing_in_it()
    {
        using var run = Editor.Start(Open());
        run.Input.Hold(Key.Down);
        run.Ticks(2);

        Press(run, Key.F1);
        run.Ticks(60);

        Assert.True(run.Game.Palette.Open);
        Assert.Equal(0, run.Game.Palette.Steps);
    }

    [Fact]
    public void The_mouse_over_it_is_not_the_scene_views()
    {
        var commands = new NotingRunner();
        var session = Open();
        using var run = Editor.Start(session, commands: commands);
        var high = OnScreen(run, session, High);
        Press(run, Key.F1);
        Assert.True(run.FrameOf(CommandPalette.PanelId).Contains(high.X, high.Y));

        run.Input.MoveMouse(high);
        run.Ticks(1);
        run.Input.Scroll(2f);
        run.Ticks(2);
        AssertLooksAsBefore(session);

        Type(run, "undo");
        Click(run, CommandPalette.RowId("undo"));
        Assert.Equal(["undo"], commands.Lines);
        Assert.False(run.Game.Palette.Open);
        AssertLooksAsBefore(session);
    }

    [Fact]
    public void Over_the_settings_window_escape_closes_the_palette_first_and_the_window_next()
    {
        var session = Open();
        using var run = Editor.Start(session);
        Click(run, "open-settings");

        Press(run, Key.F1);
        Assert.True(run.Game.Palette.Open);
        Assert.True(run.Element(CommandPalette.FieldId).Focused);

        // The settings window's own shortcut isn't its own while the palette is over it.
        PressWith(run, Key.LeftControl, Key.Comma);
        Assert.True(run.Game.SettingsWindow.Open);

        Press(run, Key.Escape);
        Assert.False(run.Game.Palette.Open);
        Assert.True(run.Game.SettingsWindow.Open);
        Assert.Equal("aside", session.Selected);

        Press(run, Key.Escape);
        Assert.False(run.Game.SettingsWindow.Open);
        Assert.Equal("aside", session.Selected);
    }

    [Fact]
    public void Settings_changed_under_it_are_still_saved()
    {
        using var run = HeadlessGame.Create<EditorGame>(1, services => services
            .AddSingleton(Open())
            .AddSingleton(new GamePlay(null, null))
            .AddSingleton(new UserData(_userFolder.Root)));
        run.Ticks(2);
        Click(run, "open-settings");
        Press(run, Key.F1);

        run.Game.Settings.Change(settings => settings.InvertLook = true);
        run.Ticks(UntilSaved);

        Assert.True(run.Game.Palette.Open);
        Assert.False(run.Game.Settings.Unsaved);
        Assert.True(new UserData(_userFolder.Root).Get<EditorSettings>().InvertLook);
    }
}
