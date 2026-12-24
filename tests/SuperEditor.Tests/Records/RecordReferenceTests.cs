using Super;
using SuperEditor.Commands;

namespace SuperEditor.Tests.Records;

/// <summary>A field that names a record, which unfolds to edit that record.</summary>
public class RecordReferenceTests
{
    private const string Steel = "upgradesTo>steel-axe>";

    private static void Write(TempProject project, string item, string json) =>
        TempFolder.Write(Path.Combine(project.Root, "content", "items", item + ".json"), json);

    [Fact]
    public void Edits_the_record_it_names_in_that_records_own_file()
    {
        using var host = RecordHost.Start("items/axe");
        string axe = host.Text("axe");
        string steel = host.Text("steel-axe");
        Assert.False(host.Has("edit:" + Steel + "weight"));

        host.Click("fold:upgradesTo");
        Assert.True(host.Shows("This edits content/items/steel-axe.json. 1 record uses it."));
        Assert.Equal("3.2", host.Value(Steel + "weight"));
        host.Enter(Steel + "weight", "4");

        Assert.Equal(steel.Replace("3.2", "4"), host.Text("steel-axe"));
        Assert.Equal(axe, host.Text("axe"));
        Assert.Equal("4", host.Value(Steel + "weight"));
        Assert.Equal("content/items/axe.json", host.Run.Game.Records.Selected);

        host.PressWithControl(Key.Z);
        Assert.Equal(steel, host.Text("steel-axe"));
        Assert.Equal("3.2", host.Value(Steel + "weight"));

        host.Click("fold:upgradesTo");
        Assert.False(host.Has("edit:" + Steel + "weight"));
    }

    [Fact]
    public void Edits_its_vectors_lists_and_resets_too()
    {
        var commands = new NotingRunner();
        using var host = RecordHost.Start("items/axe", commands);
        host.Click("fold:upgradesTo");

        host.Enter(Steel + "tags[0]", "iron");
        host.Click("reset:" + Steel + "weight");

        // The vector is further down than the panel shows.
        host.Run.Input.Scroll(-20f);
        host.Run.Ticks(30);
        host.Enter(Steel + "heldAt.x", "1");

        Assert.Equal(
        [
            """set items/steel-axe tags ["iron", "two-handed"]""",
            "unset items/steel-axe weight",
            "set items/steel-axe heldAt [1, -0.3, 0.1]",
        ], commands.Lines);
    }

    [Fact]
    public void An_edit_goes_to_the_record_it_was_begun_in()
    {
        var commands = new NotingRunner();
        using var host = RecordHost.Start("items/axe", commands);
        host.Click("fold:upgradesTo");
        host.Type(Steel + "weight", "5");
        host.Run.Game.Records.Select("content/items/bread.json");
        host.Run.Ticks(3);
        Assert.Equal(["set items/steel-axe weight 5"], commands.Lines);
    }

    [Fact]
    public void Another_name_is_another_record_which_starts_closed()
    {
        using var host = RecordHost.Start("items/axe");
        host.Click("fold:upgradesTo");
        host.Type(Steel + "weight", "5");
        host.Rewrite("axe", "\"steel-axe\"", "\"torch\"");
        Assert.False(host.Has("edit:upgradesTo>torch>weight"));
        host.Click("fold:upgradesTo");
        Assert.Equal("content/items/axe.json", host.Run.Game.Records.Selected);
        Assert.NotEqual("5", host.Value("upgradesTo>torch>weight"));
        Assert.DoesNotContain("5,", host.Text("torch"));
    }

    [Fact]
    public void Opens_one_level_and_only_a_record_that_is_there()
    {
        using var host = RecordHost.Start("items/axe", before: project =>
        {
            Write(project, "steel-axe", """{ "id": "steel-axe", "name": "S", "kind": "tool", "model": "", "upgradesTo": "axe" }""");
            Write(project, "lost", """{ "id": "lost", "name": "L", "kind": "key", "model": "", "upgradesTo": "nowhere" }""");
        });
        host.Click("fold:upgradesTo");
        Assert.True(host.Has("edit:" + Steel + "upgradesTo"));
        Assert.False(host.Has("fold:" + Steel + "upgradesTo"));

        host.Run.Game.Records.Reveal("items/lost");
        host.Run.Ticks(3);
        Assert.False(host.Has("fold:upgradesTo"));

        // It can be opened as soon as it's made.
        Write(host.Project, "nowhere", """{ "id": "nowhere", "name": "N", "kind": "key", "model": "" }""");
        host.Run.Ticks(130);
        Assert.True(host.Has("fold:upgradesTo"));
    }

    [Fact]
    public void Unfolds_an_item_of_a_list_and_what_is_wrong_shows_when_it_is_closed_again()
    {
        const string schema = """
            { "type": "object", "properties": { "id": { "type": "string" },
              "sells": { "type": "array", "default": [], "items": { "type": "string", "x-super": { "kind": "ref", "to": ["items"] } } } } }
            """;
        using var host = RecordHost.Start("shops/smith", new NotingRunner(), project =>
        {
            TempFolder.Write(Path.Combine(project.Root, "content", "shops", "smith.json"), """{ "id": "smith", "sells": ["axe", "steel-axe"] }""");
            TempFolder.Write(Path.Combine(project.Root, "content", ".schemas", "shops.schema.json"), schema);
        });

        host.Click("fold:sells[1]");
        Assert.False(host.Has("edit:sells[0]>axe>weight"));
        Assert.True(host.Shows("This edits content/items/steel-axe.json. 2 records use it."));
        host.Enter("sells[1]>steel-axe>weight", "heavy");
        host.Click("fold:sells[1]");
        Assert.True(host.Shows("heavy isn't a number."));
    }

    [Fact]
    public void Groups_of_it_fold_alike_whichever_record_it_is()
    {
        using var host = RecordHost.Start("items/axe", before: project =>
            Write(project, "other", """{ "id": "other", "name": "O", "kind": "tool", "model": "", "upgradesTo": "torch" }"""));
        host.Click("fold:upgradesTo");
        host.Click("group:" + Steel + "/Looks");
        Assert.False(host.Has("field:" + Steel + "model"));
        Assert.True(host.Has("field:model"));

        host.Run.Game.Records.Reveal("items/other");
        host.Run.Ticks(3);
        host.Click("fold:upgradesTo");
        Assert.True(host.Has("edit:upgradesTo>torch>weight"));
        Assert.False(host.Has("field:upgradesTo>torch>model"));
    }
}
