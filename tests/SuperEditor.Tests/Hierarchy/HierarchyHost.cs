using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Hierarchy;

namespace SuperEditor.Tests.Hierarchy;

/// <summary>The editor on a yard of a test's own, and what a person does in its hierarchy.</summary>
internal sealed class HierarchyHost : IDisposable
{
    public const string Yard = """
        {
          "entities": {
            "crate-4": { "transform": {}, "model": "models/crate.glb" },
            "door": {
              "opens-with": "door/handle",
              "transform": {},
              "children": {
                "handle": { "transform": {} },
              },
            },
            "zone": { "transform": {} },
          },
        }
        """;

    private const string Torch = """{ "entities": { "flame": { "transform": {} } } }""";

    private HierarchyHost(TempProject project, SceneSession session, HeadlessRun<EditorGame> run)
    {
        Project = project;
        Session = session;
        Run = run;
    }

    public TempProject Project { get; }

    public SceneSession Session { get; }

    public HeadlessRun<EditorGame> Run { get; }

    /// <summary>The rows as they show, from the top down, by path.</summary>
    public string[] Rows => [.. Session.Rows.Select(row => row.Path)];

    /// <summary>What the scene's file has in it.</summary>
    public string Text => File.ReadAllText(Project.FileOf("yard"));

    /// <summary>Whether the field for a name shows and has the keyboard.</summary>
    public bool Naming => RunHelp.Has(Run, HierarchyPanel.NameId) && Run.Element(HierarchyPanel.NameId).Focused;

    /// <summary>Starts the editor with an entity selected. Without a runner, the commands are the real ones.</summary>
    public static HierarchyHost Start(string? selected = null, ICommandRunner? commands = null, string yard = Yard)
    {
        var project = TempProject.With(("yard", yard), ("props/torch", Torch));
        var session = project.Open();
        session.Open("yard");
        session.Select(selected);
        return new HierarchyHost(project, session, Editor.Start(session, commands: commands));
    }

    public void Press(Key key)
    {
        Run.Input.Press(key);
        Run.Ticks(3);
    }

    public void PressWithControl(Key key)
    {
        Run.Input.Hold(Key.LeftControl);
        Run.Input.Press(key);
        Run.Ticks(1);
        Run.Input.Release(Key.LeftControl);
        Run.Ticks(3);
    }

    /// <summary>Types this in place of what the field for a name has.</summary>
    public void Type(string name)
    {
        PressWithControl(Key.A);
        Run.Input.Type(name);
        Run.Ticks(2);
    }

    public void Click(string id) => RunHelp.ClickAt(Run, RunHelp.Middle(Run.FrameOf(id)));

    /// <summary>Picks an item of the menu that a right click on an entity's row opens.</summary>
    public void Pick(string path, string item)
    {
        RunHelp.ClickAt(Run, RunHelp.Middle(Run.FrameOf(HierarchyPanel.RowId(path))), MouseButton.Right);
        PickItem(item);
    }

    /// <summary>Picks an item of the menu that's open.</summary>
    public void PickItem(string item) =>
        RunHelp.ClickAt(Run, RunHelp.Middle(Run.Elements.Single(element => element.Role == UiRole.MenuItem && element.Label == item).Frame));

    /// <summary>Drags an entity's row to the middle of a view, and lets it go there unless it's told not to.</summary>
    public void Drag(string path, string to, bool drop = true)
    {
        Run.Input.MoveMouse(RunHelp.Middle(Run.FrameOf(HierarchyPanel.RowId(path))));
        Run.Ticks(1);
        Run.Input.Hold(MouseButton.Left);
        Run.Ticks(1);
        var end = RunHelp.Middle(Run.FrameOf(to));
        Run.Input.MoveMouse(end - new Vector2(0f, 6f));
        Run.Ticks(1);
        Run.Input.MoveMouse(end);
        Run.Ticks(2);
        if (drop)
        {
            Run.Input.Release(MouseButton.Left);
            Run.Ticks(3);
        }
    }

    public void Dispose()
    {
        Run.Dispose();
        Project.Dispose();
    }
}
