using Super;
using Super.Testing;
using SuperEditor.Commands;
using SuperEditor.Hierarchy;

namespace SuperEditor.Tests.Hierarchy;

/// <summary>The editor on a yard of a test's own, and what a person does in its hierarchy.</summary>
internal sealed class HierarchyHost(TempProject project, HeadlessRun<EditorGame> run) : EditorHost<EditorGame>(project, run)
{
    public const string Yard = """
        {
          "entities": {
            "crate-4": { "transform": {}, "model": "models/crate.glb" },
            "door": {
              "opensWith": "door/handle",
              "transform": {},
              "children": {
                "handle": { "transform": {} },
              },
            },
            "zone": { "transform": {} },
          },
        }
        """;

    /// <summary>The rows as they show, from the top down, by path.</summary>
    public string[] Rows => [.. Session.Rows.Where(row => !row.Placed).Select(row => row.Path)];

    /// <summary>Every row that shows, with those of the entities inside placed scenes, which have // in their paths.</summary>
    public string[] AllRows => [.. Session.Rows.Select(row => row.Path)];

    /// <summary>What the scene's file has in it.</summary>
    public string Text => Project.Read("yard");

    /// <summary>Whether the field for a name shows and has the keyboard.</summary>
    public bool Naming => Has(HierarchyPanel.NameId) && Run.Element(HierarchyPanel.NameId).Focused;

    /// <summary>Starts the editor with an entity selected. Without a runner, the commands are the real ones.</summary>
    public static HierarchyHost Start(string? selected = null, ICommandRunner? commands = null, string yard = Yard)
    {
        var project = TempProject.Yard(yard);
        return new HierarchyHost(project, Editor.Start(project.Open(selected), commands: commands));
    }

    /// <summary>Picks an item of the menu that a right click on an entity's row opens.</summary>
    public void Pick(string path, string item)
    {
        Run.Click(HierarchyPanel.RowId(path), MouseButton.Right);
        Run.PickItem(item);
    }

    /// <summary>Drags an entity's row onto another's, or onto the empty part for null, and lets it go there unless it's told not to.</summary>
    public void Drag(string path, string? onto, bool drop = true) =>
        Run.DragOnto(HierarchyPanel.RowId(path), onto is null ? HierarchyPanel.EmptyId : HierarchyPanel.RowId(onto), drop);
}
