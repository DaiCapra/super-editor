using System.Numerics;
using Super.Testing;
using SuperEditor.Commands;

namespace SuperEditor.Tests.Properties;

public class PropertiesPanelTests
{
    /// <summary>The text in the panel, from top to bottom.</summary>
    private static string[] Texts(HeadlessRun<EditorGame> run)
    {
        var panel = run.FrameOf("properties");
        return [.. run.ShownText
            .Where(shown => shown.Frame.X >= panel.X && shown.Frame.Y >= panel.Y && shown.Frame.Y < panel.Bottom)
            .OrderBy(shown => shown.Frame.Y)
            .Select(shown => shown.Text)];
    }

    [Fact]
    public void Shows_nothing_but_its_header_with_no_scene_open()
    {
        using var run = Editor.Start();

        Assert.Equal(["Properties"], Texts(run));
    }

    [Fact]
    public void Says_that_nothing_is_selected()
    {
        using var host = PropertiesHost.Noting(null);

        Assert.Equal(["Properties", "Nothing is selected."], Texts(host.Run));
    }

    [Fact]
    public void Shows_an_entitys_name_and_its_path_when_it_is_under_another()
    {
        using var host = PropertiesHost.Noting("door/handle");
        Assert.Equal(["Properties", "handle", "door/handle", "Transform"], Texts(host.Run).Take(4));

        host.Session.Select("door");
        host.Run.Ticks(2);
        Assert.Equal(["Properties", "door", "Transform"], Texts(host.Run).Take(3));
    }

    [Fact]
    public void Says_which_scene_an_entity_places()
    {
        using var host = PropertiesHost.Noting("torch");

        Assert.Equal(["Properties", "torch", "Places the scene props/torch.", "Change inside", "Take out", "Transform"], Texts(host.Run).Take(6));
        Assert.Equal(["-2", "1", "0"], host.Row("position"));
    }

    [Fact]
    public void Shows_what_an_entity_has_from_the_scene_it_places_and_writes_only_what_is_typed()
    {
        using var host = PropertiesHost.Start("big door");
        host.Project.Write("props/lamp", TempProject.Lamp);
        host.Project.Write("yard", """{ "entities": { "lamp": { "scene": "props/lamp", "flame/pointLight": { "range": 9 } } } }""");
        host.Run.Ticks(40);
        host.Session.Select("lamp");
        host.Run.Ticks(2);

        // Its transform is there to change, as it has one already.
        Assert.False(host.Has("add-transform"));
        Assert.Equal(["0", "2", "0"], host.Row("position"));
        Assert.Equal(["0", "90", "0"], host.Row("rotation"));
        Assert.True(host.Has("component:flame/pointLight"));
        Assert.True(host.Shows("From props/lamp"));
        Assert.True(host.Has("given:model"));
        Assert.False(host.Has("given:transform"));
        Assert.False(host.Has("component:model"));

        host.Enter("transform.position.x", "4");
        host.Run.Ticks(20);

        Assert.Equal(
            """{ "entities": { "lamp": { "scene": "props/lamp", "flame/pointLight": { "range": 9 }, "transform": { "position": [4, 2, 0] } } } }""",
            host.Project.Read("yard"));
        Assert.Equal(["4", "2", "0"], host.Row("position"));
        Assert.Equal(["0", "90", "0"], host.Row("rotation"));

        // An entity that holds a scene with several entities at its top has nothing from that.
        host.Project.Write("yard", """{ "entities": { "torch": { "scene": "props/torch" } } }""");
        host.Run.Ticks(40);
        host.Session.Select("torch");
        host.Run.Ticks(2);
        Assert.False(host.Shows("From props/torch"));
        Assert.True(host.Has("add-transform"));
    }

    [Fact]
    public void Offers_a_transform_to_an_entity_with_none()
    {
        using var host = PropertiesHost.Noting("rules");
        Assert.True(host.Shows("This entity has no transform."));
        Assert.False(host.Has("edit:transform.position.x"));
        Assert.Equal("Add transform", host.Run.Element("add-transform").Label);

        host.Click("add-transform");

        Assert.Equal(["scene set yard rules transform {}"], host.Commands.Lines);

        host.Commands.Answer = new CommandResult(false, "yard.json can't be written to.");
        host.Click("add-transform");
        Assert.True(host.Shows("yard.json can't be written to."));
    }

    [Fact]
    public void Lists_the_other_components_in_the_files_order_and_not_the_transform()
    {
        using var host = PropertiesHost.Noting("door/handle");

        Assert.True(host.Shows("Other components"));
        Assert.True(host.Shows("model"));
        Assert.True(host.Shows("\"models/handle.glb\""));
        Assert.True(host.Shows("sound"));
        Assert.Contains(host.Run.ShownText, shown => shown.Text.StartsWith("{\"track\":\"creak.ogg\""));
        Assert.True(host.Run.FrameOf("component:model").Y < host.Run.FrameOf("component:sound").Y, "The components should be in the file's order.");
        Assert.False(host.Has("component:transform"));

        host.Session.Select("big door");
        host.Run.Ticks(2);
        Assert.False(host.Shows("Other components"));
    }

    [Fact]
    public void Cuts_a_long_value_off_on_its_one_line()
    {
        using var host = PropertiesHost.Noting("rules");
        string words = string.Join(" ", Enumerable.Repeat("a long story", 5000));
        host.Project.Write("yard", $$"""{ "entities": { "rules": { "story": { "text": "{{words}}" } } } }""");
        host.Run.Ticks(40);

        var panel = host.Run.FrameOf("properties");
        var row = host.Run.FrameOf("component:story");
        var value = host.Run.ShownText.Single(shown => shown.Text.StartsWith("{\"text\":\"a long"));
        Assert.True(value.Frame.Right <= panel.Right, "The value should end inside the panel.");
        Assert.True(row.Height < 24f, "The value should be on one line.");
    }

    [Fact]
    public void Scrolls_when_there_is_more_than_fits_and_keeps_the_fields_inside()
    {
        using var host = PropertiesHost.Noting("rules");
        string components = string.Join(", ", Enumerable.Range(0, 60).Select(i => $"\"part-{i}\": {i}"));
        host.Project.Write("yard", $$"""{ "entities": { "rules": { "transform": {}, {{components}} } } }""");
        host.Run.Ticks(40);

        var panel = host.Run.FrameOf("properties");
        Assert.True(host.Run.FrameOf("edit:transform.position.z").Right < panel.Right - 10f, "The scroll bar should have room beside the fields.");
        float before = host.Run.FrameOf("component:part-0").Y;

        host.Run.Wheel(new Vector2(panel.X + 40f, panel.Bottom - 40f), -3f);

        Assert.True(host.Run.FrameOf("component:part-0").Y < before, "The wheel should have scrolled the panel.");
    }
}
