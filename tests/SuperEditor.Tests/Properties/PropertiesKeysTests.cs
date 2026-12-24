using Super;

namespace SuperEditor.Tests.Properties;

/// <summary>
/// The editor reads keys of its own while the scene has them. A focused field keeps every key from it but the
/// modifiers and the function keys, so nothing typed in one does anything else.
/// </summary>
public class PropertiesKeysTests
{
    private const string X = "edit:transform.position.x";
    private const string Y = "edit:transform.position.y";

    [Fact]
    public void Typing_in_a_field_leaves_the_camera_and_the_selection_alone()
    {
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);
        var pivot = host.Session.Camera.Pivot;

        host.Click(X);
        host.Press(Key.F);
        host.Run.Input.Type("f12");
        host.Run.Ticks(3);

        Assert.Equal("0.55f12", host.Value(X));
        Assert.Equal(pivot, host.Session.Camera.Pivot);
        Assert.Equal("door/handle", host.Session.Selected);
        Assert.Empty(commands.Lines);
    }

    [Fact]
    public void Left_and_right_move_the_caret_and_not_the_selection()
    {
        using var host = PropertiesHost.Start("door/handle", new NotingRunner());

        host.Type(X, "13");
        host.Press(Key.Left);
        host.Run.Input.Type("2");
        host.Run.Ticks(3);
        Assert.Equal("123", host.Value(X));

        host.Press(Key.Right);
        host.Run.Input.Type("4");
        host.Run.Ticks(3);

        Assert.Equal("1234", host.Value(X));
        Assert.Equal("door/handle", host.Session.Selected);
        Assert.False(host.Session.IsCollapsed("door"));
    }

    [Fact]
    public void Up_and_down_go_to_the_row_above_and_below_and_send_what_was_typed()
    {
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);

        host.Type(X, "2");
        host.Press(Key.Down);

        Assert.True(host.Run.Element("edit:transform.rotation.x").Focused);
        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]"], commands.Lines);
        Assert.Equal("door/handle", host.Session.Selected);

        host.Press(Key.Up);
        Assert.True(host.Run.Element(X).Focused);
        Assert.Equal("door/handle", host.Session.Selected);
        Assert.Single(commands.Lines);
    }

    [Fact]
    public void Escape_gives_up_the_edit_then_leaves_the_field_and_only_then_lets_the_selection_go()
    {
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);

        // An empty field shows the file's number faintly, as that's what it goes back to.
        host.Type(X, "2");
        host.Press(Key.Escape);
        Assert.Equal("", host.Value(X));
        Assert.Equal("0.55", host.Run.Element(X).Label);
        Assert.True(host.Shows("0.55"));
        Assert.Equal("door/handle", host.Session.Selected);

        host.Press(Key.Escape);
        Assert.Equal("0.55", host.Value(X));
        Assert.False(host.Run.Element(X).Focused);
        Assert.Equal("door/handle", host.Session.Selected);

        host.Press(Key.Escape);
        Assert.Null(host.Session.Selected);
        Assert.Empty(commands.Lines);
    }

    [Fact]
    public void An_edit_given_up_with_escape_is_not_sent_when_the_field_is_left()
    {
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);

        host.Type(X, "2");
        host.Press(Key.Escape);
        host.ClickBeside();

        Assert.Equal("0.55", host.Value(X));
        Assert.Empty(commands.Lines);
    }

    [Fact]
    public void Undo_and_redo_wait_until_the_field_is_left()
    {
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);

        host.Type(X, "2");
        host.PressWithControl(Key.Z);
        host.PressWithControl(Key.Y);
        Assert.Empty(commands.Lines);
        Assert.Equal("2", host.Value(X));

        // Enter leaves the field, so the undo after it takes back what was entered.
        host.Press(Key.Enter);
        Assert.False(host.Run.Element(X).Focused);
        host.PressWithControl(Key.Z);
        host.PressWithControl(Key.Y);

        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]", "undo", "redo"], commands.Lines);
    }

    [Fact]
    public void The_arrows_step_through_the_hierarchy_again_once_the_field_is_left()
    {
        using var host = PropertiesHost.Start("door/handle", new NotingRunner());

        host.Click(X);
        host.ClickBeside();
        host.Press(Key.Up);

        Assert.Equal("door", host.Session.Selected);
    }

    [Fact]
    public void Tab_goes_to_the_next_field_in_an_editor_that_moves_focus_with_it()
    {
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);
        host.Run.Service<Input>().TabMovesFocus = true;

        host.Type(X, "2");
        host.Press(Key.Tab);

        Assert.True(host.Run.Element(Y).Focused);
        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]"], commands.Lines);
    }
}
