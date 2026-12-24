using System.Numerics;
using Super;
using Super.Testing;
using SuperEditor.Commands;
using static SuperEditor.Tests.RunHelp;

namespace SuperEditor.Tests.Properties;

/// <summary>The editor on a yard of a test's own, with one of its entities selected, and what a person does in its properties.</summary>
internal sealed class PropertiesHost : IDisposable
{
    /// <summary>
    /// A door with a handle whose scale is one number, a crate, rules with no transform, a torch that's a scene placed
    /// here, and an entity with a space in its name.
    /// </summary>
    public const string Yard = """
        // The yard behind the crypt.
        {
          "entities": {
            "door": {
              "transform": { "position": [0, 0, 4.5] },
              "children": {
                "handle": {
                  "model": "models/handle.glb", // The old one.
                  "transform": { "position": [0.55, 1.1, 0.12], "rotation": [0, -30, 0], "scale": 0.12 },
                  "sound": { "track": "creak.ogg", "volume": 0.6 },
                },
              },
            },
            "crate": { "transform": { "position": [1, 2, 3] }, "model": "models/crate.glb" },
            "rules": { "music": { "track": "music/crypt.ogg" } },
            "torch": { "scene": "props/torch", "transform": { "position": [-2, 1, 0] } },
            "big door": { "transform": {} },
          },
        }
        """;

    private const string Torch = """{ "entities": { "flame": { "transform": {}, "model": "models/flame.glb" } } }""";

    private PropertiesHost(TempProject project, SceneSession session, HeadlessRun<EditorGame> run)
    {
        Project = project;
        Session = session;
        Run = run;
    }

    public TempProject Project { get; }

    public SceneSession Session { get; }

    public HeadlessRun<EditorGame> Run { get; }

    /// <summary>Starts the editor with an entity selected. Without a runner, the commands are the real ones.</summary>
    public static PropertiesHost Start(string? selected, ICommandRunner? commands = null)
    {
        var project = TempProject.With(("yard", Yard), ("props/torch", Torch));
        var session = project.Open();
        session.Select(selected);
        return new PropertiesHost(project, session, Editor.Start(session, commands: commands));
    }

    /// <summary>What a field has in it, as the text a person sees and would edit.</summary>
    public string Value(string field) => Run.Element(field).Value!;

    /// <summary>What the three fields of a row have in them, such as those of <c>position</c>.</summary>
    public string[] Row(string row) => [.. "xyz".Select(axis => Value($"edit:transform.{row}.{axis}"))];

    public bool Shows(string text) => Run.ShownText.Any(shown => shown.Text == text);

    /// <summary>Whether a view with this id shows.</summary>
    public bool Has(string id) => RunHelp.Has(Run, id);

    /// <summary>Clicks a field and types this in place of what it had, and stays in it.</summary>
    public void Type(string field, string text)
    {
        Click(field);
        PressWithControl(Key.A);
        Run.Input.Type(text);
        Run.Ticks(2);
    }

    /// <summary>Types this in a field and presses Enter.</summary>
    public void Enter(string field, string text)
    {
        Type(field, text);
        Press(Key.Enter);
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

    /// <summary>Clicks the middle of a view as a hand does, with the button down for a few ticks.</summary>
    public void Click(string id) => ClickAt(Middle(Run.FrameOf(id)));

    public void ClickAt(Vector2 position)
    {
        Run.Input.MoveMouse(position);
        Run.Ticks(1);
        Run.Input.Hold(MouseButton.Left);
        Run.Ticks(3);
        Run.Input.Release(MouseButton.Left);
        Run.Ticks(3);
    }

    /// <summary>Clicks an empty part of the panel, which leaves a field and does nothing else.</summary>
    public void ClickBeside()
    {
        var panel = Run.FrameOf("properties");
        ClickAt(new Vector2(panel.X + panel.Width / 2f, panel.Bottom - 20f));
    }

    public void Dispose()
    {
        Run.Dispose();
        Project.Dispose();
    }
}
