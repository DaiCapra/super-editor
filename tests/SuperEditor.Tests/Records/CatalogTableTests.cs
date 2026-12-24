using System.Text.Json;
using Super;
using Super.Ui;
using SuperEditor.Records;
using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.Records;

/// <summary>A catalog as a table, several records selected at once, and records made, renamed and deleted by hand.</summary>
public class CatalogTableTests
{
    private static string FileName(string item) => $"content/items/{item}.json";

    private static string Row(string item) => "row:" + FileName(item);

    private static string Listed(string item) => RecordListPanel.RowId(FileName(item));

    /// <summary>The ids in the table from top to bottom.</summary>
    private static string[] Rows(RecordHost host)
    {
        var table = host.Run.FrameOf("catalog");
        return [.. host.Run.Elements
            .Where(element => element.Role == UiRole.Option && element.Frame.X >= table.X && element.Frame.X < table.X + table.Width)
            .OrderBy(element => element.Frame.Y)
            .Select(element => element.Label)];
    }

    /// <summary>Clicks near the left end of a row, as one of the table goes on past the window's middle.</summary>
    private static void ClickRow(RecordHost host, string id)
    {
        var frame = host.Run.FrameOf(id);
        host.Run.ClickAt(new(frame.X + 40f, frame.Y + frame.Height / 2f));
    }

    private static void ClickHolding(RecordHost host, Key key, string id)
    {
        host.Run.Input.Hold(key);
        ClickRow(host, id);
        host.Run.Input.Release(key);
        host.Run.Ticks(2);
    }

    private static void TypeFilter(RecordHost host, string filter)
    {
        host.Click("catalog-filter");
        host.Type(filter);
    }

    /// <summary>Types another id for the selected record, and stays in the field.</summary>
    private static void TypeId(RecordHost host, string id)
    {
        host.Press(Key.F2);
        host.Retype(id);
    }

    private static string[] Picked(RecordHost host) => [.. host.Records.Group.Select(record => record.Id)];

    [Fact]
    public void Shows_every_record_with_its_fields_where_the_scene_was()
    {
        using var host = RecordHost.Start();
        Assert.False(host.Has("catalog"));

        host.Click(SideTabs.RecordsId);

        Assert.False(host.Has("scene-view"));
        Assert.Equal(["axe", "bread", "crypt-key", "steel-axe", "torch"], Rows(host));
        Assert.True(host.Has("sort:weight"));
        Assert.True(host.Has("sort:healing.amount"));

        host.Click(SideTabs.HierarchyId);
        Assert.True(host.Has("scene-view"));
    }

    [Fact]
    public void A_title_sorts_by_its_field_then_the_other_way_and_then_by_id_again()
    {
        using var host = RecordHost.Start("items/axe");

        host.Click("sort:chopPower");
        string[] up = Rows(host);
        host.Click("sort:chopPower");
        string[] down = Rows(host);
        host.Click("sort:chopPower");

        Assert.Equal(["axe", "bread", "crypt-key", "steel-axe", "torch"], Rows(host));
        Assert.NotEqual(up, down);
        double[] powers = [.. up.Select(id => JsonDocument.Parse(host.Text(id), new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true })
            .RootElement.TryGetProperty("chopPower", out var power) ? power.GetDouble() : 1)];
        Assert.Equal(powers.Order(), powers);
    }

    [Fact]
    public void The_arrows_go_through_the_table_as_it_is_sorted()
    {
        using var host = RecordHost.Start("items/axe");
        host.Click("sort:id");
        host.Click("sort:id");
        Assert.Equal(["torch", "steel-axe", "crypt-key", "bread", "axe"], Rows(host));

        host.Press(Key.Up);

        Assert.Equal(["bread"], Picked(host));
    }

    [Theory]
    [InlineData("axe", new[] { "axe", "steel-axe" })]
    [InlineData("kind:food", new[] { "bread" })]
    [InlineData("chopPower>=4 id:steel", new[] { "steel-axe" })]
    [InlineData("nothing-like-it", new string[0])]
    public void The_filter_leaves_the_rows_that_have_every_word(string filter, string[] left)
    {
        using var host = RecordHost.Start("items/bread");
        TypeFilter(host, filter);

        // A word is looked for in every field, so the axe that names another is found by that too.
        Assert.Equal(left, Rows(host));
        Assert.Equal(left.Length == 0, host.Has("catalog-empty"));
        Assert.Equal(5, host.Records.InCatalog.Count);
    }

    [Fact]
    public void Control_and_shift_select_several_and_the_form_sets_a_field_in_them_all_with_one_undo()
    {
        using var host = RecordHost.Start("items/axe");
        var before = host.Project.Files();

        ClickHolding(host, Key.LeftShift, Row("crypt-key"));
        Assert.Equal(["axe", "bread", "crypt-key"], Picked(host));
        ClickHolding(host, Key.LeftControl, Listed("bread"));
        Assert.Equal(["axe", "crypt-key"], Picked(host));
        Assert.True(host.Shows("2 records"));
        Assert.True(host.Shows("2 records in items"));
        Assert.Equal("", host.Value("weight"));

        host.Enter("weight", "7");

        Assert.Contains("\"weight\": 7", host.Text("axe"));
        Assert.Contains("\"weight\": 7", host.Text("crypt-key"));
        Assert.Equal("7", host.Value("weight"));
        Assert.Equal(before[FileName("bread")], host.Project.Files()[FileName("bread")]);

        host.Undo();
        Assert.Equal(before, host.Project.Files());
        Assert.Equal("", host.Value("weight"));
    }

    [Fact]
    public void A_mixed_field_takes_the_default_for_all_and_nothing_typed_changes_nothing()
    {
        using var host = RecordHost.Start("items/axe");
        ClickHolding(host, Key.LeftControl, Row("steel-axe"));
        var before = host.Project.Files();

        host.Click("edit:chopPower");
        host.Press(Key.Enter);
        Assert.Equal(before, host.Project.Files());

        host.Enter("chopPower", "1");
        Assert.Contains("\"chopPower\": 1", host.Text("axe"));
        Assert.Contains("\"chopPower\": 1", host.Text("steel-axe"));
    }

    [Fact]
    public void What_was_typed_for_several_is_set_in_them_when_another_is_clicked()
    {
        using var host = RecordHost.Start("items/axe");
        ClickHolding(host, Key.LeftControl, Row("bread"));
        string torch = host.Text("torch");
        host.Type("weight", "7");

        ClickRow(host, Row("torch"));
        host.Run.Ticks(3);

        Assert.Contains("\"weight\": 7", host.Text("axe"));
        Assert.Contains("\"weight\": 7", host.Text("bread"));
        Assert.Equal(torch, host.Text("torch"));
        Assert.Equal(["torch"], Picked(host));
    }

    [Fact]
    public void Add_makes_a_record_and_types_its_id()
    {
        using var host = RecordHost.Start("items/axe");

        host.Click(RecordListPanel.AddId);
        Assert.True(File.Exists(host.FileOf("new")));
        host.Type("pickaxe");
        host.Press(Key.Enter);

        Assert.False(File.Exists(host.FileOf("new")));
        Assert.Contains("\"id\": \"pickaxe\"", host.Text("pickaxe"));
        Assert.Equal(["pickaxe"], Picked(host));
        Assert.False(host.Has(RecordListPanel.NameId));

        host.Undo(2);
        Assert.False(File.Exists(host.FileOf("new")));
        Assert.Null(host.Records.Selected);
    }

    [Fact]
    public void Keys_rename_duplicate_and_delete()
    {
        using var host = RecordHost.Start("items/steel-axe");
        var before = host.Project.Files();

        TypeId(host, "great-axe");
        host.Press(Key.Enter);
        Assert.Contains("\"great-axe\"", host.Text("axe"));
        Assert.Equal(["great-axe"], Picked(host));

        host.PressWithControl(Key.D);
        Assert.Equal(["great-axe-2"], Picked(host));
        host.Press(Key.Delete);
        Assert.False(File.Exists(host.FileOf("great-axe-2")));
        Assert.Empty(Picked(host));

        host.Undo(3);
        Assert.Equal(before, host.Project.Files());
    }

    [Fact]
    public void Escape_leaves_an_id_as_it_was_and_a_refused_one_stays_to_be_changed()
    {
        using var host = RecordHost.Start("items/bread");
        var before = host.Project.Files();
        TypeId(host, "axe");

        host.Press(Key.Enter);
        Assert.True(host.Has(RecordListPanel.NameId));
        host.Press(Key.Escape);

        Assert.False(host.Has(RecordListPanel.NameId));
        Assert.Equal(before, host.Project.Files());
        Assert.Equal(["bread"], Picked(host));
    }

    [Fact]
    public void Control_a_and_delete_delete_every_record_the_filter_left()
    {
        using var host = RecordHost.Start("items/bread");
        TypeFilter(host, "kind:food");
        ClickRow(host, Row("bread"));

        host.PressWithControl(Key.A);
        host.Press(Key.Delete);

        Assert.False(File.Exists(host.FileOf("bread")));
        Assert.True(File.Exists(host.FileOf("axe")));
    }

    [Fact]
    public void A_click_on_another_catalog_shows_that_one()
    {
        using var host = RecordHost.Start("items/axe", before: project =>
        {
            project.WriteFile("content/.schemas/shops.schema.json", """{ "type": "object", "properties": { "id": { "type": "string" }, "owner": { "type": "string" } } }""");
            project.WriteFile("content/shops/inn.json", """{ "id": "inn", "owner": "Mara" }""");
        });

        host.Click(RecordListPanel.CatalogId("shops"));

        Assert.Equal(["inn"], Rows(host));
        Assert.True(host.Has("sort:owner"));
        Assert.Null(host.Records.Selected);
        ClickHolding(host, Key.LeftControl, "row:content/shops/inn.json");
        ClickHolding(host, Key.LeftControl, Listed("axe"));
        Assert.Equal(["axe"], Picked(host));
        Assert.Equal(5, Rows(host).Length);
    }
}
