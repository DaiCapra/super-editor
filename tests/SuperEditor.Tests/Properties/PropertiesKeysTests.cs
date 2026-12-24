using Super;

namespace SuperEditor.Tests.Properties;

/// <summary>
/// The editor reads keys of its own while the scene has them. A focused field keeps every key from it but the
/// modifiers and the function keys, so nothing typed in one does anything else.
/// </summary>
public sealed class PropertiesKeysTests : IDisposable
{
    private const string X = "transform.position.x";
    private const string Y = "transform.position.y";

    private readonly PropertiesHost _host = PropertiesHost.Noting("door/handle");

    public void Dispose() => _host.Dispose();

    [Fact]
    public void Typing_in_a_field_leaves_the_camera_and_the_selection_alone()
    {
        var pivot = _host.Session.Camera.Pivot;

        _host.Click("edit:" + X);
        _host.Press(Key.F);
        _host.Type("f12");

        Assert.Equal("0.55f12", _host.Value(X));
        Assert.Equal(pivot, _host.Session.Camera.Pivot);
        Assert.Equal("door/handle", _host.Session.Selected);
        Assert.Empty(_host.Commands.Lines);
    }

    [Fact]
    public void Left_and_right_move_the_caret_and_not_the_selection()
    {
        _host.Type(X, "13");
        _host.Press(Key.Left);
        _host.Type("2");
        Assert.Equal("123", _host.Value(X));

        _host.Press(Key.Right);
        _host.Type("4");

        Assert.Equal("1234", _host.Value(X));
        Assert.Equal("door/handle", _host.Session.Selected);
        Assert.False(_host.Session.IsCollapsed("door"));
    }

    [Fact]
    public void Up_and_down_go_to_the_row_above_and_below_and_send_what_was_typed()
    {
        _host.Type(X, "2");
        _host.Press(Key.Down);

        Assert.True(_host.Run.Element("edit:transform.rotation.x").Focused);
        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]"], _host.Commands.Lines);
        Assert.Equal("door/handle", _host.Session.Selected);

        _host.Press(Key.Up);
        Assert.True(_host.Run.Element("edit:" + X).Focused);
        Assert.Equal("door/handle", _host.Session.Selected);
        Assert.Single(_host.Commands.Lines);
    }

    [Fact]
    public void Escape_gives_up_the_edit_then_leaves_the_field_and_only_then_lets_the_selection_go()
    {
        // An empty field shows the file's number faintly, as that's what it goes back to.
        _host.Type(X, "2");
        _host.Press(Key.Escape);
        Assert.Equal("", _host.Value(X));
        Assert.Equal("0.55", _host.Run.Element("edit:" + X).Label);
        Assert.True(_host.Shows("0.55"));
        Assert.Equal("door/handle", _host.Session.Selected);

        _host.Press(Key.Escape);
        Assert.Equal("0.55", _host.Value(X));
        Assert.False(_host.Run.Element("edit:" + X).Focused);
        Assert.Equal("door/handle", _host.Session.Selected);

        _host.Press(Key.Escape);
        Assert.Null(_host.Session.Selected);
        Assert.Empty(_host.Commands.Lines);
    }

    [Fact]
    public void An_edit_given_up_with_escape_is_not_sent_when_the_field_is_left()
    {
        _host.Type(X, "2");
        _host.Press(Key.Escape);
        _host.ClickBeside();

        Assert.Equal("0.55", _host.Value(X));
        Assert.Empty(_host.Commands.Lines);
    }

    [Fact]
    public void Undo_and_redo_wait_until_the_field_is_left()
    {
        _host.Type(X, "2");
        _host.PressWithControl(Key.Z);
        _host.PressWithControl(Key.Y);
        Assert.Empty(_host.Commands.Lines);
        Assert.Equal("2", _host.Value(X));

        // Enter leaves the field, so the undo after it takes back what was entered.
        _host.Press(Key.Enter);
        Assert.False(_host.Run.Element("edit:" + X).Focused);
        _host.PressWithControl(Key.Z);
        _host.PressWithControl(Key.Y);

        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]", "undo", "redo"], _host.Commands.Lines);
    }

    [Fact]
    public void The_arrows_step_through_the_hierarchy_again_once_the_field_is_left()
    {
        _host.Click("edit:" + X);
        _host.ClickBeside();
        _host.Press(Key.Up);

        Assert.Equal("door", _host.Session.Selected);
    }

    [Fact]
    public void Tab_goes_to_the_next_field_in_an_editor_that_moves_focus_with_it()
    {
        _host.Run.Service<Input>().TabMovesFocus = true;

        _host.Type(X, "2");
        _host.Press(Key.Tab);

        Assert.True(_host.Run.Element("edit:" + Y).Focused);
        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]"], _host.Commands.Lines);
    }
}
