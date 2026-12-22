using SuperEditor.Hierarchy;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Hierarchy;

public class HierarchyRowsTests
{
    private static Scene Read(string text) => SceneReader.Read(text).Scene!;

    [Fact]
    public void Lists_each_entity_under_its_parent_by_name_whatever_order_the_file_has()
    {
        var scene = Read("""
            {
              "entities": {
                "tree-10": {},
                "tree-2": {},
                "door": { "children": { "leaf": {}, "handle": {} } },
              },
            }
            """);

        var rows = HierarchyRows.Of(scene, _ => false);

        Assert.Equal(["door", "door/handle", "door/leaf", "tree-2", "tree-10"], rows.Select(row => row.Path));
        Assert.Equal([0, 1, 1, 0, 0], rows.Select(row => row.Depth));
        Assert.True(rows[0] is { HasChildren: true, Open: true });
        Assert.True(rows[1] is { Name: "handle", HasChildren: false, Open: false });
    }

    [Fact]
    public void Leaves_out_what_is_under_a_closed_entity()
    {
        var scene = Read("""{ "entities": { "door": { "children": { "leaf": { "children": { "knocker": {} } } } }, "floor": {} } }""");

        var rows = HierarchyRows.Of(scene, path => path == "door");

        Assert.Equal(["door", "floor"], rows.Select(row => row.Path));
        Assert.True(rows[0] is { HasChildren: true, Open: false });
    }

    [Fact]
    public void Says_what_kind_of_thing_each_entity_is()
    {
        var scene = Read("""
            {
              "entities": {
                "a-door": { "model": "models/door.glb" },
                "b-spawn": { "transform": {} },
                "c-rules": { "music": {} },
                "d-torch": { "scene": "props/torch", "transform": {}, "model": "models/override.glb" },
              },
            }
            """);

        var rows = HierarchyRows.Of(scene, _ => false);

        Assert.Equal([EntityKind.Model, EntityKind.Place, EntityKind.Data, EntityKind.Scene], rows.Select(row => row.Kind));
        Assert.Equal([null, null, null, "props/torch"], rows.Select(row => row.Note));
    }
}
