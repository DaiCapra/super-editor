using System.Numerics;
using Super;
using Super.Testing;
using SuperEditor.Commands;

namespace SuperEditor.Tests.Properties;

/// <summary>The editor on a yard of a test's own, with one of its entities selected, and what a person does in its properties.</summary>
internal sealed class PropertiesHost(TempProject project, HeadlessRun<EditorGame> run) : EditorHost<EditorGame>(project, run)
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

    /// <summary>Starts the editor with an entity selected and commands that change nothing, as they're only noted.</summary>
    public static PropertiesHost Noting(string? selected) => Start(selected, new NotingRunner());

    /// <summary>Starts the editor with an entity selected. Without a runner, the commands are the real ones.</summary>
    public static PropertiesHost Start(string? selected, ICommandRunner? commands = null)
    {
        var project = TempProject.Yard(Yard);
        return new PropertiesHost(project, Editor.Start(project.Open(selected), commands: commands));
    }

    /// <summary>What the three fields of a row have in them, such as those of <c>position</c>.</summary>
    public string[] Row(string row) => [.. "xyz".Select(axis => Value($"transform.{row}.{axis}")!)];

    /// <summary>Clicks as a hand does, with the button down for a few ticks.</summary>
    public override void ClickAt(Vector2 place)
    {
        Run.HoldAt(place);
        Run.Ticks(2);
        Run.LetGo();
    }

    /// <summary>Clicks an empty part of the panel, which leaves a field and does nothing else.</summary>
    public void ClickBeside()
    {
        var panel = Run.FrameOf("properties");
        ClickAt(new Vector2(panel.Middle.X, panel.Bottom - 20f));
    }
}
