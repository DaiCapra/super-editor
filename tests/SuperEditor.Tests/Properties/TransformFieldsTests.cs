using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Hierarchy;

namespace SuperEditor.Tests.Properties;

public sealed class TransformFieldsTests : IDisposable
{
    private const string X = "transform.position.x";
    private const string Refusal = "refused:transform.position";
    private const string Y = "transform.position.y";

    private readonly PropertiesHost _host = PropertiesHost.Noting("door/handle");

    public void Dispose() => _host.Dispose();

    [Theory]
    [InlineData("position", "x", "transform.position [7.5, 1.1, 0.12]")]
    [InlineData("position", "y", "transform.position [0.55, 7.5, 0.12]")]
    [InlineData("position", "z", "transform.position [0.55, 1.1, 7.5]")]
    [InlineData("rotation", "x", "transform.rotation [7.5, -30, 0]")]
    [InlineData("rotation", "y", "transform.rotation [0, 7.5, 0]")]
    [InlineData("rotation", "z", "transform.rotation [0, -30, 7.5]")]
    [InlineData("scale", "x", "transform.scale [7.5, 0.12, 0.12]")]
    [InlineData("scale", "y", "transform.scale [0.12, 7.5, 0.12]")]
    [InlineData("scale", "z", "transform.scale [0.12, 0.12, 7.5]")]
    public void Sends_all_three_numbers_of_the_row_when_one_is_typed_and_entered(string row, string axis, string expected)
    {
        _host.Enter($"transform.{row}.{axis}", "7.5");

        Assert.Equal([$"scene set yard door/handle {expected}"], _host.Commands.Lines);
    }

    [Fact]
    public void Shows_the_numbers_as_the_file_has_them()
    {
        Assert.Equal(["0.55", "1.1", "0.12"], _host.Row("position"));
        Assert.Equal(["0", "-30", "0"], _host.Row("rotation"));
        Assert.Equal(["0.12", "0.12", "0.12"], _host.Row("scale"));
        Assert.Equal("Position X", _host.Run.Element("edit:" + X).Label);

        // What the file leaves out has the value it gets by being left out.
        _host.Session.Select("crate");
        _host.Run.Ticks(2);
        Assert.Equal(["1", "2", "3"], _host.Row("position"));
        Assert.Equal(["0", "0", "0"], _host.Row("rotation"));
        Assert.Equal(["1", "1", "1"], _host.Row("scale"));
    }

    [Fact]
    public void Sends_nothing_while_a_number_is_typed_and_once_when_its_field_is_left()
    {
        _host.Type(X, "2");
        _host.Run.Ticks(30);
        Assert.Empty(_host.Commands.Lines);
        Assert.Equal("2", _host.Value(X));

        _host.ClickBeside();
        _host.Run.Ticks(30);
        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]"], _host.Commands.Lines);
    }

    [Fact]
    public void Sends_once_for_enter_and_nothing_more_when_the_field_is_left_after_it()
    {
        _host.Enter(X, "2");
        _host.ClickBeside();
        _host.Click("edit:" + Y);
        _host.ClickBeside();

        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]"], _host.Commands.Lines);
    }

    [Theory]
    [InlineData("title-bar")]
    [InlineData("status")]
    [InlineData("edit:" + Y)]
    public void Sends_what_was_typed_when_something_else_in_the_window_is_clicked(string clicked)
    {
        _host.Type(X, "2");
        _host.Click(clicked);

        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]"], _host.Commands.Lines);
    }

    [Fact]
    public void Sends_what_was_typed_when_the_scene_view_is_clicked()
    {
        var view = _host.Run.FrameOf("scene-view");

        _host.Type(X, "2");
        _host.ClickAt(new Vector2(view.X + view.Width / 2f, view.Y + 60f));

        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]"], _host.Commands.Lines);
    }

    [Fact]
    public void Sends_what_was_typed_for_the_entity_it_was_typed_for_when_another_is_selected()
    {
        _host.Type(X, "2");
        _host.Click(HierarchyPanel.RowId("crate"));

        Assert.Equal("crate", _host.Session.Selected);
        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]"], _host.Commands.Lines);
        Assert.Equal(["1", "2", "3"], _host.Row("position"));

        // A quick click goes down and up between two ticks, so the entity is another one by the time the field knows.
        _host.Type(X, "5");
        _host.Run.Click(HierarchyPanel.RowId("rules"));

        Assert.Equal("rules", _host.Session.Selected);
        Assert.Equal("scene set yard crate transform.position [5, 2, 3]", _host.Commands.Lines[^1]);
        Assert.Equal(2, _host.Commands.Lines.Count);
    }

    [Theory]
    [InlineData("0.55")]
    [InlineData("0.550")]
    [InlineData(" 0.55 ")]
    [InlineData("0,55")]
    [InlineData("")]
    [InlineData("-")]
    [InlineData("abc")]
    [InlineData("1,2,3")]
    [InlineData("1.2.3")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("1e99")]
    public void Sends_nothing_for_the_number_the_file_has_or_for_what_is_no_number_and_shows_the_files_again(string typed)
    {
        _host.Enter(X, typed);
        Assert.Equal("0.55", _host.Value(X));

        _host.Type(X, typed);
        _host.ClickBeside();
        Assert.Equal("0.55", _host.Value(X));

        Assert.Empty(_host.Commands.Lines);
    }

    [Theory]
    [InlineData("1,5", "1.5")]
    [InlineData(",5", "0.5")]
    [InlineData("-2,25", "-2.25")]
    [InlineData("+3", "3")]
    [InlineData("1e-3", "0.001")]
    [InlineData("-0", "0")]
    public void Takes_a_number_the_ways_people_write_one(string typed, string sent)
    {
        _host.Enter(X, typed);

        Assert.Equal([$"scene set yard door/handle transform.position [{sent}, 1.1, 0.12]"], _host.Commands.Lines);
    }

    [Fact]
    public void Puts_a_name_with_a_space_in_it_in_quotes()
    {
        using var host = PropertiesHost.Noting("big door");

        host.Enter("transform.scale.z", "2");

        Assert.Equal(["scene set yard \"big door\" transform.scale [1, 1, 2]"], host.Commands.Lines);
    }

    [Fact]
    public void Says_why_a_change_was_refused_until_one_works()
    {
        using var host = PropertiesHost.Start("door/handle", NotingRunner.Refusing("yard.json can't be written to."));

        host.Enter(X, "2");
        var refused = host.Run.ShownText.Single(shown => shown.Text == "yard.json can't be written to.");
        Assert.InRange(refused.Frame.Y, host.Run.FrameOf("edit:" + X).Bottom, host.Run.FrameOf("edit:transform.rotation.x").Y);
        Assert.Equal(Theme.Dark.Colors.Destructive, refused.Color);
        Assert.Equal("0.55", host.Value(X));

        // It's about what was typed before, so it goes as soon as something else is.
        host.Type(Y, "3");
        Assert.False(host.Has(Refusal));
        host.Press(Key.Enter);
        Assert.True(host.Has(Refusal));

        host.Commands.Answer = new CommandResult(true, "Done.");
        host.Enter(X, "2");
        Assert.False(host.Has(Refusal));
    }

    [Fact]
    public void Forgets_a_refusal_when_another_entity_is_selected_or_an_undo_works()
    {
        using var host = PropertiesHost.Start("door/handle", NotingRunner.Refusing("yard.json can't be written to."));

        host.Enter(X, "2");
        Assert.True(host.Has(Refusal));
        host.Click(HierarchyPanel.RowId("crate"));
        Assert.False(host.Has(Refusal));
        host.Click(HierarchyPanel.RowId("door/handle"));
        Assert.False(host.Has(Refusal));

        host.Enter(X, "2");
        Assert.True(host.Has(Refusal));
        host.Commands.Answer = new CommandResult(true, "Undone.");
        host.PressWithControl(Key.Z);
        Assert.Equal("undo", host.Commands.Lines[^1]);
        Assert.False(host.Has(Refusal));
    }

    [Fact]
    public void Shows_the_new_numbers_when_the_file_changes()
    {
        _host.Project.Write("yard", PropertiesHost.Yard.Replace("[0.55, 1.1, 0.12]", "[4, 5.25, -6]"));
        _host.Run.Ticks(40);

        Assert.Equal(["4", "5.25", "-6"], _host.Row("position"));
    }

    [Fact]
    public void Keeps_a_change_to_the_file_beside_the_number_being_typed()
    {
        _host.Type(X, "2");
        _host.Project.Write("yard", PropertiesHost.Yard.Replace("[0.55, 1.1, 0.12]", "[4, 5.25, -6]"));
        _host.Run.Ticks(40);
        Assert.Equal(["2", "5.25", "-6"], _host.Row("position"));

        _host.Press(Key.Enter);
        Assert.Equal(["scene set yard door/handle transform.position [2, 5.25, -6]"], _host.Commands.Lines);
    }

    [Fact]
    public void Drops_what_was_typed_for_an_entity_the_file_no_longer_has()
    {
        using var host = PropertiesHost.Noting("crate");

        host.Type(X, "2");
        host.Project.Write("yard", PropertiesHost.Yard.Replace("\"crate\"", "\"barrel\""));
        host.Run.Ticks(40);

        Assert.Null(host.Session.Selected);
        Assert.Empty(host.Commands.Lines);
    }

    [Fact]
    public void Shows_the_start_of_a_number_too_long_for_its_field_until_it_is_clicked()
    {
        using var host = PropertiesHost.Noting("crate");
        host.Project.Write("yard", PropertiesHost.Yard.Replace("[1, 2, 3]", "[0.33333334, 2, 3]"));
        host.Run.Ticks(40);

        // The field itself has the whole number, scrolled to its end. The start is drawn over it.
        Assert.Equal("0.33333334", host.Value(X));
        var field = host.Run.FrameOf("edit:" + X);
        var start = host.Run.ShownText.Single(shown => shown.Text.StartsWith("0.33") && shown.Color.A > 0f);
        Assert.InRange(start.Frame.X, field.X, field.X + 10f);

        host.Click("edit:" + X);
        var whole = host.Run.ShownText.Single(shown => shown.Text.StartsWith("0.33"));
        Assert.True(whole.Color.A > 0f);
        Assert.Equal("0.33333334", whole.Text);
        Assert.Equal(host.Run.FrameOf("edit:transform.scale.x").Width, host.Run.FrameOf("edit:" + X).Width);
    }

    [Fact]
    public void Says_why_a_text_is_no_number()
    {
        _host.Enter(X, "abc");
        Assert.True(_host.Shows("abc isn't a number."));
        _host.Enter(Y, "1e99");
        Assert.True(_host.Shows("1e99 is too big a number."));
        Assert.False(_host.Shows("abc isn't a number."));
    }

    [Fact]
    public void Reset_takes_a_value_out_of_the_file_and_is_only_there_for_one_the_file_has()
    {
        using var host = PropertiesHost.Start("door/handle");
        Assert.True(host.Has("reset:transform.position"));
        string file = host.Project.FileOf("yard");
        string before = File.ReadAllText(file);

        host.Click("reset:transform.rotation");

        Assert.Equal(before.Replace(" \"rotation\": [0, -30, 0],", ""), File.ReadAllText(file));
        Assert.Equal(["0", "0", "0"], host.Row("rotation"));
        Assert.False(host.Has("reset:transform.rotation"));
        host.PressWithControl(Key.Z);
        Assert.Equal(before, File.ReadAllText(file));
    }

    [Fact]
    public void A_typed_position_is_written_to_the_scenes_file_and_undo_puts_the_file_back()
    {
        using var host = PropertiesHost.Start("door/handle");
        string file = host.Project.FileOf("yard");
        string before = File.ReadAllText(file);

        host.Enter("transform.position.y", "1.5");

        string after = File.ReadAllText(file);
        Assert.Equal(before.Replace("[0.55, 1.1, 0.12]", "[0.55, 1.5, 0.12]"), after);
        Assert.NotEqual(before, after);
        Assert.Equal(["0.55", "1.5", "0.12"], host.Row("position"));

        host.PressWithControl(Key.Z);

        Assert.Equal(before, File.ReadAllText(file));
        Assert.Equal(["0.55", "1.1", "0.12"], host.Row("position"));
    }
}
