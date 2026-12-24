using System.Diagnostics;
using Super;
using SuperEditor.Commands;
using SuperEditor.Forms;
using SuperEditor.Records;

namespace SuperEditor.Tests.Records;

public class RecordFormTests
{
    [Fact]
    public void Shows_what_the_file_has_and_the_defaults_of_the_rest()
    {
        using var host = RecordHost.Start("items/crypt-key", new NotingRunner());
        Assert.Equal("1", host.Value("weight"));
        Assert.Equal("key", host.Value("kind"));
        Assert.True(host.Shows("Upgrades to"));
        Assert.True(host.Shows("kg"));
        Assert.False(host.Has("field:id"));
        Assert.False(host.Has("field:$schema"));

        host.Run.Game.Records.Reveal("items/axe");
        host.Run.Ticks(2);
        Assert.Equal("Woodcutter's axe", host.Value("name"));
        Assert.True(host.Shows("Chop power"));
        Assert.True(host.Shows("hp"));
        Assert.Equal("3", host.Value("chopPower"));
        Assert.Equal("models/axe.glb", host.Value("model"));
        Assert.Equal("wood", host.Value("tags[0]"));
        Assert.Equal("two-handed", host.Value("tags[1]"));
    }

    [Fact]
    public void An_edit_of_each_kind_changes_only_its_line_and_undo_puts_the_file_back()
    {
        using var host = RecordHost.Start("items/axe");
        string before = host.Text("axe");

        host.Enter("weight", "3,5");
        string weight = before.Replace("\"weight\": 2.5", "\"weight\": 3.5");
        Assert.Equal(weight, host.Text("axe"));
        Assert.Equal("3.5", host.Value("weight"));

        host.Enter("name", "The \"big\" axe");
        string name = weight.Replace("Woodcutter's axe", "The \\\"big\\\" axe");
        Assert.Equal(name, host.Text("axe"));

        host.Pick("kind", "weapon");
        string kind = name.Replace("\"tool\"", "\"weapon\"");
        Assert.Equal(kind, host.Text("axe"));
        Assert.Equal("weapon", host.Value("kind"));

        host.Click("edit:stackable");
        Assert.Contains("\"stackable\": true", host.Text("axe"));

        for (int i = 0; i < 4; i++)
        {
            host.PressWithControl(Key.Z);
        }

        Assert.Equal(before, host.Text("axe"));
        Assert.Equal("2.5", host.Value("weight"));
        Assert.Equal("tool", host.Value("kind"));
    }

    [Fact]
    public void Sends_one_command_when_a_field_is_left()
    {
        var commands = new NotingRunner();
        using var host = RecordHost.Start("items/bread", commands);

        host.Type("healing.amount", "4");
        Assert.Empty(commands.Lines);
        host.Click("record-id");

        Assert.Equal(["set items/bread healing.amount 4"], commands.Lines);
    }

    [Fact]
    public void Finishes_an_edit_when_another_record_is_selected()
    {
        var commands = new NotingRunner();
        using var host = RecordHost.Start("items/axe", commands);

        host.Type("weight", "9");
        host.Click(RecordListPanel.RowId("content/items/torch.json"));

        Assert.Equal(["set items/axe weight 9"], commands.Lines);
        Assert.Equal("content/items/torch.json", host.Run.Game.Records.Selected);
    }

    [Fact]
    public void Escape_gives_up_an_edit_and_the_keys_go_back_to_the_list()
    {
        var commands = new NotingRunner();
        using var host = RecordHost.Start("items/axe", commands);

        host.Type("name", "Nothing");
        host.Press(Key.Down);
        Assert.Equal("content/items/axe.json", host.Run.Game.Records.Selected);
        host.Press(Key.Escape);

        Assert.Empty(commands.Lines);
        Assert.Equal("Woodcutter's axe", host.Value("name"));
        Assert.Equal("content/items/axe.json", host.Run.Game.Records.Selected);

        host.Press(Key.Down);
        Assert.Equal("content/items/bread.json", host.Run.Game.Records.Selected);
    }

    [Theory]
    [InlineData("chopPower", "99", "set items/axe chopPower 10")]
    [InlineData("chopPower", "-4", "set items/axe chopPower 0")]
    [InlineData("weight", "0.10", "set items/axe weight 0.1")]
    [InlineData("upgradesTo", "", "set items/axe upgradesTo null")]
    [InlineData("name", "", "set items/axe name \"\"")]
    [InlineData("chopPower", "3", null)]
    [InlineData("chopPower", "", null)]
    [InlineData("weight", "2.50", null)]
    public void Makes_what_was_typed_a_value_the_field_can_have(string field, string typed, string? command)
    {
        var commands = new NotingRunner();
        using var host = RecordHost.Start("items/axe", commands);

        host.Enter(field, typed);

        Assert.Equal(command is null ? [] : [command], commands.Lines);
    }

    [Theory]
    [InlineData("weight", "heavy", "heavy isn't a number.")]
    [InlineData("chopPower", "2.5", "2.5 isn't a whole number.")]
    public void Says_why_a_text_is_no_value_and_keeps_the_one_there_was(string field, string typed, string why)
    {
        var commands = new NotingRunner();
        using var host = RecordHost.Start("items/axe", commands);
        string? before = host.Value(field);

        host.Enter(field, typed);

        Assert.Empty(commands.Lines);
        Assert.True(host.Shows(why));
        Assert.Equal(before, host.Value(field));

        host.Enter(field, "7");
        Assert.False(host.Shows(why));
    }

    [Fact]
    public void Says_beside_the_field_why_a_command_was_refused()
    {
        using var host = RecordHost.Start("items/axe", NotingRunner.Refusing("axe.json can't be written to."));

        host.Click("edit:stackable");

        Assert.True(host.Has("refused:stackable"));
        Assert.Contains(host.Run.ShownText, shown => shown.Text == "axe.json can't be written to.");
    }

    [Fact]
    public void Reset_takes_a_value_out_and_is_only_there_when_there_is_one_to_take()
    {
        using var host = RecordHost.Start("items/axe");
        string before = host.Text("axe");
        Assert.False(host.Has(FieldRow.ResetId("name")));
        Assert.False(host.Has(FieldRow.ResetId("stackable")));

        host.Click(FieldRow.ResetId("weight"));

        Assert.Equal(before.Replace("  \"weight\": 2.5,\n", "").ReplaceLineEndings("\n"), host.Text("axe").ReplaceLineEndings("\n"));
        Assert.Equal("1", host.Value("weight"));
        Assert.False(host.Has(FieldRow.ResetId("weight")));
    }

    [Fact]
    public void A_slider_is_one_command_once_it_rests()
    {
        var commands = new NotingRunner();
        using var host = RecordHost.Start("items/axe", commands);
        Assert.False(host.Has("slide:weight"));

        host.Hold("chopPower", 0.5f);
        host.MoveTo("chopPower", 0.99f);
        Assert.Empty(commands.Lines);
        Assert.Equal("10", host.Value("chopPower"));
        host.Release();
        host.Run.Ticks(30);

        Assert.Equal(["set items/axe chopPower 10"], commands.Lines);
    }

    [Fact]
    public void Undo_right_after_a_slider_takes_that_back()
    {
        using var host = RecordHost.Start("items/axe");
        string before = host.Text("axe");
        host.Hold("chopPower", 0.99f);
        host.Release();

        host.PressWithControl(Key.Z);
        host.Run.Ticks(30);

        Assert.Equal(before, host.Text("axe"));
        Assert.Equal("3", host.Value("chopPower"));
    }

    [Fact]
    public void Follows_the_file_when_something_else_changes_it()
    {
        using var host = RecordHost.Start("items/axe");

        host.Rewrite("axe", "\"weight\": 2.5", "\"weight\": 8");

        Assert.Equal("8", host.Value("weight"));
    }

    [Fact]
    public void Shows_a_missing_field_an_unknown_one_and_a_value_the_schema_does_not_allow()
    {
        using var host = RecordHost.Start("items/odd", new NotingRunner(), project =>
            File.WriteAllText(Path.Combine(project.Root, "content", "items", "odd.json"),
                """{ "id": "odd", "kind": "hat", "weight": "many", "colour": "red", "healing": {}, "model": 5 }"""));

        Assert.True(host.Has("refused:name"));
        Assert.True(host.Has("refused:healing.amount"));
        Assert.True(host.Has("field:colour"));
        Assert.Equal("hat", host.Value("kind"));
        Assert.Equal("\"many\"", host.Value("weight"));
        Assert.Equal("5", host.Value("model"));
    }

    [Fact]
    public void Offers_neither_as_well_for_a_yes_or_no_that_can_be_null_and_ignores_hints_it_does_not_know()
    {
        const string schema = """
            {
              "type": "object",
              "properties": {
                "id": { "type": "string" },
                "lit": { "type": ["boolean", "null"], "default": null, "x-super": { "kind": "new-thing", "glow": 3 } },
                "count": { "type": ["integer", "null"], "default": null },
                "a.b": { "type": "string", "default": "" }
              },
              "required": ["id"]
            }
            """;
        var commands = new NotingRunner();
        using var host = RecordHost.Start("lamps/oil", commands, project =>
        {
            string content = Path.Combine(project.Root, "content");
            Directory.CreateDirectory(Path.Combine(content, "lamps"));
            File.WriteAllText(Path.Combine(content, "lamps", "oil.json"), """{ "id": "oil", "count": 2 }""");
            File.WriteAllText(Path.Combine(content, ".schemas", "lamps.schema.json"), schema);
        });
        Assert.Equal("None", host.Value("lit"));
        Assert.False(host.Has("edit:a.b"));

        host.Pick("lit", "Yes");
        host.Enter("count", "");

        Assert.Equal(["set lamps/oil lit true", "set lamps/oil count null"], commands.Lines);
    }

    [Fact]
    public void Keeps_every_digit_of_a_big_whole_number()
    {
        var schema = FieldSchema.Read("""{ "type": "integer" }""");
        var field = new FormField("seed", "Seed", schema, null, false);

        Assert.Equal("9007199254740993", NumberEditor.Read(field, "9007199254740993").Json);
        Assert.Equal("-0.5", NumberEditor.Read(field with { Schema = FieldSchema.Read("""{ "type": "number" }""") }, "-,5").Json);
    }

    [Fact]
    public void An_edit_in_a_form_with_200_fields_shows_within_a_tenth_of_a_second()
    {
        string fields = string.Join(",", Enumerable.Range(0, 200).Select(i => $$""" "f{{i}}": { "type": "number", "default": 0, "minimum": 0, "maximum": 10 } """));
        using var host = RecordHost.Start("big/one", before: project =>
        {
            string content = Path.Combine(project.Root, "content");
            Directory.CreateDirectory(Path.Combine(content, "big"));
            File.WriteAllText(Path.Combine(content, "big", "one.json"), """{ "id": "one", "f0": 1 }""");
            File.WriteAllText(Path.Combine(content, ".schemas", "big.schema.json"), $$"""{ "type": "object", "properties": { "id": { "type": "string" }, {{fields}} } }""");
        });
        host.Enter("f0", "2");
        host.Type("f0", "3");

        var best = TimeSpan.MaxValue;
        for (int i = 4; i < 9; i++)
        {
            host.Type("f0", i.ToString());
            var clock = Stopwatch.StartNew();
            host.Run.Input.Press(Key.Enter);
            host.Run.Ticks(2);
            best = clock.Elapsed < best ? clock.Elapsed : best;
            Assert.Equal(i.ToString(), host.Value("f0"));
        }

        Assert.True(best < TimeSpan.FromMilliseconds(100), $"It took {best.TotalMilliseconds:0} ms.");
    }
}
