using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Docking;
using SuperEditor.Hierarchy;
using SuperEditor.Keyboard;
using SuperEditor.Play;
using SuperEditor.SceneView;
using SuperEditor.Settings;
using SuperEditor.Tests.Play;

namespace SuperEditor.Tests.Keyboard;

/// <summary>The settings window's page of shortcuts in the editor itself, and what other keys then do and show.</summary>
public sealed class ShortcutsInEditorTests : IDisposable
{
    private readonly TempFolder _folder = new();
    private readonly TempGame _game = new();
    private readonly TempProject _project = TempProject.Yard(SceneView.SceneViewHost.Yard);
    private readonly HeadlessRun<EditorGame> _run;

    public ShortcutsInEditorTests() => _run = Editor.Start(_project.Open("near"), _game.Play, userData: new UserData(_folder.Root));

    private SettingsWindowState Window => _run.Game.SettingsWindow;

    private EditorSettings Settings => _run.Game.Settings.Values;

    public void Dispose()
    {
        _run.Dispose();
        _project.Dispose();
        _game.Dispose();
        _folder.Dispose();
    }

    /// <summary>Opens the page and clicks a shortcut's keys, scrolling to them first.</summary>
    private void Listen(Shortcut shortcut)
    {
        Window.Show("shortcuts");
        _run.Ticks(3);
        var content = _run.FrameOf("settings-content");
        for (int i = 0; i < 60 && _run.FrameOf(SettingsWindow.RowId(shortcut.Id)).Bottom > content.Bottom; i++)
        {
            _run.Wheel(content.Middle, -1f);
        }

        _run.Click(SettingsWindow.KeysId(shortcut.Id));
        Assert.Equal(shortcut.Id, Window.Listening);
    }

    /// <summary>Closes the window, whose last keys are gone two ticks later.</summary>
    private void CloseWindow()
    {
        Window.Close();
        _run.Ticks(2);
    }

    private string Shown(Shortcut shortcut) => _run.Element(SettingsWindow.KeysId(shortcut.Id)).Value!;

    /// <summary>The texts of the tooltip over a view.</summary>
    private string[] TipOf(string id)
    {
        // Away first, so that it's a tooltip made now.
        _run.MoveTo(new Vector2(2f, _run.FrameOf("status-bar").Y - 2f), ticks: 30);
        var before = _run.ShownText.Select(shown => shown.Text).ToList();
        _run.MoveTo(_run.FrameOf(id).Middle, ticks: 90);
        var after = _run.ShownText.Select(shown => shown.Text).ToList();
        before.ForEach(text => after.Remove(text));
        return [.. after];
    }

    [Fact]
    public void Gives_a_shortcut_the_keys_that_are_pressed_and_keeps_them_for_the_next_run()
    {
        Listen(Shortcuts.Stop);
        Assert.Equal("Press keys…", Shown(Shortcuts.Stop));

        // Ctrl alone is only the start of it, and Ctrl+P opens no palette meanwhile.
        _run.Press(Key.LeftControl);
        Assert.Equal(Shortcuts.Stop.Id, Window.Listening);
        _run.PressWith(Key.LeftControl, Key.K);

        Assert.Null(Window.Listening);
        Assert.Equal("Ctrl+K", Shown(Shortcuts.Stop));
        Assert.True(Window.Open);
        Assert.Equal("Ctrl+K", new UserData(_folder.Root).Get<EditorSettings>().Shortcuts["shortcuts.stop"]);

        CloseWindow();
        _run.Press(Key.F5);
        Assert.Equal(PlayState.Building, _game.Play.State);
        _run.Press(Key.F6);
        Assert.Equal(PlayState.Building, _game.Play.State);
        _run.Press(Key.K);
        Assert.Equal(PlayState.Building, _game.Play.State);
        _run.PressWith(Key.LeftControl, Key.K);
        TempGame.Until(_game.Play, () => _game.Play.State == PlayState.Stopped, "the build to stop", () => _run.Ticks(1));
    }

    [Fact]
    public void Takes_keys_that_do_something_else_and_says_what_on_both()
    {
        Listen(Shortcuts.Stop);
        _run.PressWith(Key.LeftControl, Key.P);

        Assert.False(_run.Game.Palette.Open);
        Assert.Equal("Ctrl+P", Shown(Shortcuts.Stop));
        Assert.Contains(_run.ShownText, shown => shown.Text == "Also the keys of: Command palette");
        Assert.True(_run.Has(SettingsWindow.KeysNoteId(Shortcuts.Stop.Id)));
        Assert.True(_run.Has(SettingsWindow.KeysNoteId(Shortcuts.Palette.Id)));

        // A right click puts it back, as with any setting.
        _run.ClickAt(_run.FrameOf(SettingsWindow.KeysId(Shortcuts.Stop.Id)).Middle, MouseButton.Right);
        Assert.Equal("F6", Shown(Shortcuts.Stop));
        Assert.False(_run.Has(SettingsWindow.KeysNoteId(Shortcuts.Palette.Id)));
    }

    [Fact]
    public void Leaves_the_keys_with_Escape_and_the_window_open_and_refuses_the_ones_the_editor_keeps()
    {
        Listen(Shortcuts.Play);
        _run.Press(Key.Down);
        Assert.Contains(_run.ShownText, shown => shown.Text == "Down is kept for moving through lists and fields. Press another.");
        Assert.Equal(Shortcuts.Play.Id, Window.Listening);

        _run.Press(Key.Escape);
        Assert.Null(Window.Listening);
        Assert.True(Window.Open);
        Assert.Equal("F5", Shown(Shortcuts.Play));
        Assert.Empty(Settings.Shortcuts);

        _run.Press(Key.Escape);
        Assert.False(Window.Open);
    }

    [Fact]
    public void Takes_the_keys_away_with_the_button_beside_them()
    {
        Listen(Shortcuts.Play);
        _run.Click(SettingsWindow.NoKeysId(Shortcuts.Play.Id));

        Assert.Equal("None", Shown(Shortcuts.Play));
        Assert.Null(Window.Listening);
        CloseWindow();
        _run.Press(Key.F5);
        Assert.Equal(PlayState.Stopped, _game.Play.State);
        Assert.DoesNotContain("F5", TipOf(PlayControls.PlayId));
    }

    [Fact]
    public void Stops_waiting_when_the_window_closes_or_shows_another_page()
    {
        Listen(Shortcuts.Play);
        _run.Click(SettingsWindow.TabId("camera"));
        Assert.Null(Window.Listening);

        Listen(Shortcuts.Play);
        CloseWindow();
        _run.Press(Key.F8);
        Window.Show();
        Assert.Null(Window.Listening);
        Assert.Empty(Settings.Shortcuts);
    }

    [Fact]
    public void Flies_with_another_key_and_leaves_out_what_is_held_with_it()
    {
        Listen(Shortcuts.FlyForward);
        _run.PressWith(Key.LeftShift, Key.I);
        Assert.Equal("I", Shown(Shortcuts.FlyForward));
        CloseWindow();

        Assert.False(Flies(Key.W));
        Assert.True(Flies(Key.I));

        bool Flies(Key key)
        {
            var camera = _run.Service<SceneSession>().Camera;
            _run.MoveTo(_run.FrameOf("scene-view").Middle, ticks: 2);
            _run.Input.Hold(MouseButton.Right);
            _run.Ticks(2);
            var from = camera.Current.Position;
            _run.Input.Hold(key);
            _run.Ticks(20);
            bool flew = Vector3.Distance(from, camera.Current.Position) > 0.1f;
            _run.Input.Release(key);
            _run.Input.Release(MouseButton.Right);
            _run.Ticks(60);
            return flew;
        }
    }

    [Fact]
    public void Shows_the_keys_in_the_tooltip_of_everything_that_has_a_shortcut()
    {
        Assert.Contains("F5", TipOf(PlayControls.PlayId));
        Assert.Contains("Ctrl+,", TipOf("open-settings"));
        Assert.Contains("Ctrl+1", TipOf(DockHeader.TabId(EditorPanel.Scene)));
        Assert.Contains("Ctrl+2", TipOf(DockHeader.TabId(EditorPanel.Game)));
        Assert.Contains("F", TipOf("scene-tool:frame"));
        Assert.Contains("W", TipOf("scene-tool:handle-move"));
        Assert.Contains("E", TipOf("scene-tool:handle-rotate"));
        Assert.Contains("R", TipOf("scene-tool:handle-scale"));
        Assert.Contains("Ctrl+G", TipOf("scene-tool:snap"));

        // One with no shortcut has only its text.
        Assert.Single(TipOf("scene-tool:grid"));

        _run.Click(DockHeader.TabId(EditorPanel.Game));
        Assert.Contains("F5", TipOf(GameViewPane.StartId));
        _run.Press(Key.F5);
        Assert.Contains("F6", TipOf(PlayControls.StopId));
    }

    [Fact]
    public void Shows_other_keys_in_tooltips_and_menus_as_soon_as_they_are_given()
    {
        _run.Click(HierarchyPanel.RowId("near"));
        Assert.Contains("W", TipOf("scene-tool:handle-move"));
        _run.Game.Settings.Change(settings =>
        {
            Shortcuts.Move.Set(settings, new KeyChord(Key.F9));
            Shortcuts.Rename.Set(settings, new KeyChord(Key.F10));
            Shortcuts.Top.Set(settings, new KeyChord(Key.F11));
        });
        _run.Ticks(2);

        Assert.Contains("F9", TipOf("scene-tool:handle-move"));
        _run.Click(HierarchyPanel.RowId("near"), MouseButton.Right);
        _run.Ticks(20);
        Assert.True(_run.Shows("F10"));
        Assert.False(_run.Shows("F2"));
        _run.Press(Key.Escape);
        _run.Ticks(20);
        _run.Click("scene-tool:view");
        _run.Ticks(20);
        Assert.True(_run.Shows("F11"));
        Assert.False(_run.Shows("Num 7"));
    }

    [Fact]
    public void Leaves_a_letter_to_the_palettes_box_when_it_opens_the_palette()
    {
        _run.Game.Settings.Change(settings => Shortcuts.Palette.Set(settings, new KeyChord(Key.P)));
        _run.Press(Key.P);
        Assert.True(_run.Game.Palette.Open);
        _run.Ticks(5);

        _run.Press(Key.P);
        Assert.True(_run.Game.Palette.Open);
        _run.Press(Key.F1);
        Assert.False(_run.Game.Palette.Open);
    }

    [Fact]
    public void Tells_keys_apart_by_what_is_held_with_them()
    {
        var drawing = _run.Game.Viewport.Drawing;
        _run.Press(Key.E);
        Assert.Equal(HandleTool.Rotate, drawing.Tool);
        _run.PressWith(Key.LeftControl, Key.R);
        Assert.Equal(HandleTool.Rotate, drawing.Tool);
        _run.PressWith(Key.LeftShift, Key.F5);
        Assert.Equal(PlayState.Stopped, _game.Play.State);
    }
}
