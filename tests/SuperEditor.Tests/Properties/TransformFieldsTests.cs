using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Hierarchy;

namespace SuperEditor.Tests.Properties;

public class TransformFieldsTests
{
    private const string X = "edit:transform.position.x";
    private const string Refusal = "refused:transform.position";
    private const string Y = "edit:transform.position.y";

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
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);

        host.Enter($"edit:transform.{row}.{axis}", "7.5");

        Assert.Equal([$"scene set yard door/handle {expected}"], commands.Lines);
    }

    [Fact]
    public void Shows_the_numbers_as_the_file_has_them()
    {
        using var host = PropertiesHost.Start("door/handle", new NotingRunner());

        Assert.Equal(["0.55", "1.1", "0.12"], host.Row("position"));
        Assert.Equal(["0", "-30", "0"], host.Row("rotation"));
        Assert.Equal(["0.12", "0.12", "0.12"], host.Row("scale"));
        Assert.Equal("Position X", host.Run.Element(X).Label);

        // What the file leaves out has the value it gets by being left out.
        host.Session.Select("crate");
        host.Run.Ticks(2);
        Assert.Equal(["1", "2", "3"], host.Row("position"));
        Assert.Equal(["0", "0", "0"], host.Row("rotation"));
        Assert.Equal(["1", "1", "1"], host.Row("scale"));
    }

    [Fact]
    public void Sends_nothing_while_a_number_is_typed_and_once_when_its_field_is_left()
    {
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);

        host.Type(X, "2");
        host.Run.Ticks(30);
        Assert.Empty(commands.Lines);
        Assert.Equal("2", host.Value(X));

        host.ClickBeside();
        host.Run.Ticks(30);
        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]"], commands.Lines);
    }

    [Fact]
    public void Sends_once_for_enter_and_nothing_more_when_the_field_is_left_after_it()
    {
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);

        host.Enter(X, "2");
        host.ClickBeside();
        host.Click(Y);
        host.ClickBeside();

        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]"], commands.Lines);
    }

    [Theory]
    [InlineData("title-bar")]
    [InlineData("status")]
    [InlineData(Y)]
    public void Sends_what_was_typed_when_something_else_in_the_window_is_clicked(string clicked)
    {
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);

        host.Type(X, "2");
        host.Click(clicked);

        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]"], commands.Lines);
    }

    [Fact]
    public void Sends_what_was_typed_when_the_scene_view_is_clicked()
    {
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);
        var view = host.Run.FrameOf("scene-view");

        host.Type(X, "2");
        host.ClickAt(new Vector2(view.X + view.Width / 2f, view.Y + 60f));

        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]"], commands.Lines);
    }

    [Fact]
    public void Sends_what_was_typed_for_the_entity_it_was_typed_for_when_another_is_selected()
    {
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);

        host.Type(X, "2");
        host.Click(HierarchyPanel.RowId("crate"));

        Assert.Equal("crate", host.Session.Selected);
        Assert.Equal(["scene set yard door/handle transform.position [2, 1.1, 0.12]"], commands.Lines);
        Assert.Equal(["1", "2", "3"], host.Row("position"));

        // A quick click goes down and up between two ticks, so the entity is another one by the time the field knows.
        host.Type(X, "5");
        host.Run.Input.Click(HierarchyPanel.RowId("rules"));
        host.Run.Ticks(3);

        Assert.Equal("rules", host.Session.Selected);
        Assert.Equal("scene set yard crate transform.position [5, 2, 3]", commands.Lines[^1]);
        Assert.Equal(2, commands.Lines.Count);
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
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);

        host.Enter(X, typed);
        Assert.Equal("0.55", host.Value(X));

        host.Type(X, typed);
        host.ClickBeside();
        Assert.Equal("0.55", host.Value(X));

        Assert.Empty(commands.Lines);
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
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);

        host.Enter(X, typed);

        Assert.Equal([$"scene set yard door/handle transform.position [{sent}, 1.1, 0.12]"], commands.Lines);
    }

    [Fact]
    public void Puts_a_name_with_a_space_in_it_in_quotes()
    {
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("big door", commands);

        host.Enter("edit:transform.scale.z", "2");

        Assert.Equal(["scene set yard \"big door\" transform.scale [1, 1, 2]"], commands.Lines);
    }

    [Fact]
    public void Says_why_a_change_was_refused_until_one_works()
    {
        var commands = NotingRunner.Refusing("yard.json can't be written to.");
        using var host = PropertiesHost.Start("door/handle", commands);

        host.Enter(X, "2");
        var refused = host.Run.ShownText.Single(shown => shown.Text == "yard.json can't be written to.");
        Assert.InRange(refused.Frame.Y, host.Run.FrameOf(X).Bottom, host.Run.FrameOf("edit:transform.rotation.x").Y);
        Assert.Equal(Theme.Dark.Colors.Destructive, refused.Color);
        Assert.Equal("0.55", host.Value(X));

        // It's about what was typed before, so it goes as soon as something else is.
        host.Type(Y, "3");
        Assert.False(host.Has(Refusal));
        host.Press(Key.Enter);
        Assert.True(host.Has(Refusal));

        commands.Answer = new CommandResult(true, "Done.");
        host.Enter(X, "2");
        Assert.False(host.Has(Refusal));
    }

    [Fact]
    public void Forgets_a_refusal_when_another_entity_is_selected_or_an_undo_works()
    {
        var commands = NotingRunner.Refusing("yard.json can't be written to.");
        using var host = PropertiesHost.Start("door/handle", commands);

        host.Enter(X, "2");
        Assert.True(host.Has(Refusal));
        host.Click(HierarchyPanel.RowId("crate"));
        Assert.False(host.Has(Refusal));
        host.Click(HierarchyPanel.RowId("door/handle"));
        Assert.False(host.Has(Refusal));

        host.Enter(X, "2");
        Assert.True(host.Has(Refusal));
        commands.Answer = new CommandResult(true, "Undone.");
        host.PressWithControl(Key.Z);
        Assert.Equal("undo", commands.Lines[^1]);
        Assert.False(host.Has(Refusal));
    }

    [Fact]
    public void Shows_the_new_numbers_when_the_file_changes()
    {
        using var host = PropertiesHost.Start("door/handle", new NotingRunner());

        host.Project.Write("yard", PropertiesHost.Yard.Replace("[0.55, 1.1, 0.12]", "[4, 5.25, -6]"));
        host.Run.Ticks(40);

        Assert.Equal(["4", "5.25", "-6"], host.Row("position"));
    }

    [Fact]
    public void Keeps_a_change_to_the_file_beside_the_number_being_typed()
    {
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("door/handle", commands);

        host.Type(X, "2");
        host.Project.Write("yard", PropertiesHost.Yard.Replace("[0.55, 1.1, 0.12]", "[4, 5.25, -6]"));
        host.Run.Ticks(40);
        Assert.Equal(["2", "5.25", "-6"], host.Row("position"));

        host.Press(Key.Enter);
        Assert.Equal(["scene set yard door/handle transform.position [2, 5.25, -6]"], commands.Lines);
    }

    [Fact]
    public void Drops_what_was_typed_for_an_entity_the_file_no_longer_has()
    {
        var commands = new NotingRunner();
        using var host = PropertiesHost.Start("crate", commands);

        host.Type(X, "2");
        host.Project.Write("yard", PropertiesHost.Yard.Replace("\"crate\"", "\"barrel\""));
        host.Run.Ticks(40);

        Assert.Null(host.Session.Selected);
        Assert.Empty(commands.Lines);
    }

    [Fact]
    public void Shows_the_start_of_a_number_too_long_for_its_field_until_it_is_clicked()
    {
        using var host = PropertiesHost.Start("crate", new NotingRunner());
        host.Project.Write("yard", PropertiesHost.Yard.Replace("[1, 2, 3]", "[0.33333334, 2, 3]"));
        host.Run.Ticks(40);

        // The field itself has the whole number, scrolled to its end. The start is drawn over it.
        Assert.Equal("0.33333334", host.Value(X));
        var field = host.Run.FrameOf(X);
        var start = host.Run.ShownText.Single(shown => shown.Text.StartsWith("0.33") && shown.Color.A > 0f);
        Assert.InRange(start.Frame.X, field.X, field.X + 10f);

        host.Click(X);
        var whole = host.Run.ShownText.Single(shown => shown.Text.StartsWith("0.33"));
        Assert.True(whole.Color.A > 0f);
        Assert.Equal("0.33333334", whole.Text);
        Assert.Equal(host.Run.FrameOf("edit:transform.scale.x").Width, host.Run.FrameOf(X).Width);
    }

    [Fact]
    public void Says_why_a_text_is_no_number()
    {
        using var host = PropertiesHost.Start("door/handle", new NotingRunner());

        host.Enter(X, "abc");
        Assert.True(host.Shows("abc isn't a number."));
        host.Enter(Y, "1e99");
        Assert.True(host.Shows("1e99 is too big a number."));
        Assert.False(host.Shows("abc isn't a number."));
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
}
