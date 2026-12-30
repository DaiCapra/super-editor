using SuperEditor.Hierarchy;

namespace SuperEditor.Tests.Hierarchy;

/// <summary>What the menu on an entity's row does with scenes.</summary>
public class HierarchyScenesTests
{
    [Fact]
    public void Makes_a_prefab_of_an_entity_and_keeps_it_selected()
    {
        using var host = HierarchyHost.Start("zone");

        host.Pick("door", "Make prefab");

        Assert.Equal("door", host.Session.Selected);
        Assert.Equal("yard", host.Session.Name);
        Assert.Contains("door.prefab", host.Session.Names);
        Assert.Contains("\"prefab\": \"door\"", host.Text);
        Assert.NotNull(host.Session.Whole!.Scene.Find("door//handle"));

        host.PressWithControl(Super.Key.Z);
        Assert.Equal(HierarchyHost.Yard, host.Text);
        Assert.DoesNotContain("door.prefab", host.Session.Names);
    }

    [Theory]
    [InlineData("door", "door-2")]
    [InlineData("Door", "Door-2")]
    [InlineData("crate-4", "crate-4")]
    [InlineData("What?!", "What-!")]
    [InlineData("big door", "big door")]
    [InlineData("???", "prefab")]
    [InlineData("con", "prefab")]
    public void Picks_a_free_name_that_a_file_can_have(string entity, string prefab)
    {
        using var project = TempProject.With(("attic", $$"""{ "entities": { "{{entity}}": {} } }"""), ("door.prefab", """{ "entities": { "door": {} } }"""), ("crate-4", """{ "entities": {} }"""));
        var session = project.Open();
        var runner = new NotingRunner();

        new HierarchyEdits(session, runner).MakePrefab(entity);

        Assert.Equal([$"scene extract attic {SuperEditor.Commands.CommandArguments.Written(entity)} {SuperEditor.Commands.CommandArguments.Written(prefab + ".prefab")}"], runner.Lines);
    }

    [Fact]
    public void Opens_the_scene_that_an_entity_places()
    {
        using var host = HierarchyHost.Start(yard: """{ "entities": { "torch": { "scene": "props/torch" }, "zone": {} } }""");

        host.Pick("torch", "Open props/torch");

        Assert.Equal("props/torch", host.Session.Name);
    }

    [Fact]
    public void Only_a_scene_that_is_there_can_be_opened()
    {
        using var project = TempProject.With(("yard", """{ "entities": { "lost": { "scene": "gone" }, "zone": {}, "self": { "scene": "yard" } } }"""));
        var edits = new HierarchyEdits(project.Open(), new NotingRunner());

        Assert.Null(edits.OpensOn("lost"));
        Assert.Null(edits.OpensOn("zone"));
        Assert.Equal("yard", edits.OpensOn("self"));
    }
}
