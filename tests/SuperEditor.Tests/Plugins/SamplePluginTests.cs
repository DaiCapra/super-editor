using SuperEditor.Tests.Records;

namespace SuperEditor.Tests.Plugins;

/// <summary>The field editors in <c>samples/crypt/src/Crypt.Fields</c>, in the editor as it is now.</summary>
public class SamplePluginTests
{
    private const string Cell = "content/items/axe.json>chopPower";

    /// <summary>How many pips of a field are lit.</summary>
    private static int Lit(RecordHost host, string field, int pips = 10) =>
        Enumerable.Range(1, pips).Count(pip => host.Run.Element($"edit:{field}:{pip}").Checked == true);

    [Fact]
    public void Its_editor_draws_the_field_and_changes_only_that_line_and_undo_puts_the_file_back()
    {
        using var host = PluginProject.Start("items/axe", PluginProject.Sample);
        string before = host.Text("axe");
        Assert.Empty(host.Problems());
        Assert.Equal(3, Lit(host, "chopPower"));

        host.Click("edit:chopPower:5");
        Assert.Equal(before.Replace("\"chopPower\": 3,", "\"chopPower\": 5,"), host.Text("axe"));
        Assert.Equal(5, Lit(host, "chopPower"));

        // The last one that's lit goes out.
        host.Click("edit:chopPower:5");
        Assert.Equal(before.Replace("\"chopPower\": 3,", "\"chopPower\": 4,"), host.Text("axe"));

        host.Undo(2);
        Assert.Equal(before, host.Text("axe"));
        Assert.Equal(3, Lit(host, "chopPower"));
    }

    [Fact]
    public void The_fields_it_does_not_name_are_edited_with_the_editors_own()
    {
        using var host = PluginProject.Start("items/bread", PluginProject.Sample);

        // This is measured in hp too, but there's far too much of it for pips.
        Assert.Equal("15", host.Value("healing.amount"));
        Assert.False(host.Has("edit:healing.amount:1"));

        string before = host.Text("bread");
        host.Enter("weight", "0.5");
        Assert.Equal(before.Replace("\"weight\": 0.4", "\"weight\": 0.5"), host.Text("bread"));
    }

    [Fact]
    public void Its_editor_is_in_the_cells_of_the_catalog_too()
    {
        using var host = PluginProject.Start("items/axe", PluginProject.Sample);
        string before = host.Text("axe");
        Assert.Equal(3, Lit(host, Cell));

        host.Click($"edit:{Cell}:7");

        Assert.Equal(before.Replace("\"chopPower\": 3,", "\"chopPower\": 7,"), host.Text("axe"));
        Assert.Equal(7, Lit(host, Cell));
        Assert.Equal(7, Lit(host, "chopPower"));
    }

    [Fact]
    public void A_default_shows_and_can_be_changed_and_reset()
    {
        using var host = PluginProject.Start("items/torch", PluginProject.Sample);
        string before = host.Text("torch");
        Assert.Equal(1, Lit(host, "chopPower"));
        Assert.False(host.Has("reset:chopPower"));

        host.Click("edit:chopPower:2");
        Assert.Contains("\"chopPower\": 2", host.Text("torch"));

        host.Click("reset:chopPower");
        Assert.Equal(before, host.Text("torch"));
        Assert.Equal(1, Lit(host, "chopPower"));
    }

    [Fact]
    public void Several_records_that_differ_say_so_and_are_set_as_one()
    {
        using var host = PluginProject.Start("items/axe", PluginProject.Sample);
        host.Records.PickAll(["content/items/axe.json", "content/items/steel-axe.json"]);
        host.Run.Ticks(3);
        Assert.Equal(0, Lit(host, "chopPower"));

        host.Click("edit:chopPower:6");

        Assert.Contains("\"chopPower\": 6,", host.Text("axe"));
        Assert.Contains("\"chopPower\": 6,", host.Text("steel-axe"));
        host.Undo();
        Assert.Contains("\"chopPower\": 3,", host.Text("axe"));
        Assert.Contains("\"chopPower\": 7,", host.Text("steel-axe"));
    }

    [Fact]
    public void It_edits_an_item_of_a_list_without_touching_the_rest_of_it()
    {
        const string trap = """
            {
              "id": "darts",
              "hits": [
                2, // the first dart
                4,
              ],
            }
            """;
        using var host = PluginProject.Start("traps/darts", PluginProject.Sample, project =>
        {
            project.WriteFile("content/.schemas/traps.schema.json", RecordHost.Schema("""
                "hits": { "type": "array", "default": [], "items": { "type": "integer", "minimum": 0, "maximum": 5, "x-super": { "unit": "hp" } } }
                """));
            project.WriteFile("content/traps/darts.json", trap);
        });
        Assert.Equal(2, Lit(host, "hits[0]", pips: 5));

        host.Click("edit:hits[1]:1");

        Assert.Equal(trap.Replace("4,", "1,"), host.Text("traps/darts"));
    }

    [Fact]
    public void A_value_it_has_no_pips_for_is_said_as_the_file_has_it()
    {
        using var host = PluginProject.Start("items/axe", PluginProject.Sample, project =>
        {
            string file = Path.Combine(project.Root, "content", "items", "axe.json");
            project.WriteFile(file, File.ReadAllText(file).Replace("\"chopPower\": 3,", "\"chopPower\": 30,"));
        });

        Assert.True(host.Shows("30"));
        host.Click("edit:chopPower:9");
        Assert.Contains("\"chopPower\": 9,", host.Text("axe"));
    }
}
