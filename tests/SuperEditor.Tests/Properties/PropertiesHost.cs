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

    /// <summary>
    /// The same on a yard and a lamp of the test's own, in a project whose game has written which components a scene can
    /// have: <see cref="Schema"/>. The commands are the real ones without a runner.
    /// </summary>
    public static PropertiesHost WithComponents(string yard, string? selected, ICommandRunner? commands = null, string schema = Schema)
    {
        var project = TempProject.YardWithLamp(yard);
        project.WriteFile(SchemaFile, schema);
        return new PropertiesHost(project, Editor.Start(project.Open(selected), commands: commands));
    }

    public const string SchemaFile = "content/.schemas/scenes.schema.json";

    /// <summary>A few components as a game writes them: ones whose main value can stand for them, a tag, one with an object in it, and one with any keys.</summary>
    public const string Schema = """
        {
          "type": "object",
          "properties": { "entities": { "$ref": "#/$defs/entities" } },
          "$defs": {
            "entities": { "type": "object", "additionalProperties": { "$ref": "#/$defs/entity" } },
            "entity": { "type": "object", "properties": { "children": { "$ref": "#/$defs/entities" }, "model": { "anyOf": [{ "$ref": "#/$defs/components/model" }, { "type": "null" }] } } },
            "components": {
              "transform": { "type": "object", "properties": { "position": { "type": "array", "items": { "type": "number" }, "minItems": 3, "maxItems": 3 } }, "additionalProperties": false },
              "static": { "type": "object", "additionalProperties": false },
              "model": {
                "anyOf": [
                  { "type": "string", "x-super": { "kind": "modelRef" } },
                  {
                    "type": "object",
                    "properties": {
                      "value": { "type": "string", "x-super": { "kind": "modelRef" } },
                      "opacity": { "type": "number", "default": 1 },
                      "range": { "type": ["object", "null"], "properties": { "from": { "type": "number", "default": 0 }, "to": { "type": "number", "default": 50 } }, "default": null }
                    },
                    "required": ["value"],
                    "additionalProperties": false
                  }
                ]
              },
              "opens": {
                "anyOf": [
                  { "type": "string", "x-super": { "kind": "entity" } },
                  { "type": "object", "properties": { "value": { "type": "string", "x-super": { "kind": "entity" } } }, "required": ["value"], "additionalProperties": false }
                ]
              },
              "pointLight": {
                "type": "object",
                "properties": {
                  "color": { "type": "array", "items": { "type": "number" }, "minItems": 3, "maxItems": 3 },
                  "range": { "type": "number" },
                  "shadows": { "type": "boolean" },
                  "falloff": { "type": "object", "properties": { "start": { "type": "number", "default": 0.85 }, "curve": { "type": "number", "default": 1 } } }
                },
                "required": ["color", "range"],
                "additionalProperties": false
              },
              "sound": { "type": "object", "properties": { "clip": { "type": "string", "x-super": { "kind": "soundRef" } }, "volume": { "type": "number", "default": 1 } }, "required": ["clip"] },
              "door": { "type": "object", "properties": { "leadsTo": { "type": ["string", "null"], "default": null, "x-super": { "kind": "scene" } } } },
              "emitter": { "type": "object", "properties": { "effect": { "type": "string", "x-super": { "kind": "effect" } }, "every": { "type": "number" } }, "required": ["effect", "every"] },
              "labels": { "type": "object", "additionalProperties": { "type": "string" } }
            }
          }
        }
        """;

    /// <summary>What the three fields of a row have in them, such as those of <c>position</c>.</summary>
    public string[] Row(string row) => [.. "xyz".Select(axis => Value($"transform.{row}.{axis}")!)];

    /// <summary>Clicks as a hand does, with the button down for a few ticks.</summary>
    public override void ClickAt(Vector2 place)
    {
        Run.HoldAt(place);
        Run.Ticks(2);
        Run.LetGo();
    }

    /// <summary>Scrolls the panel to its end, where the last components are.</summary>
    public void ToEnd() => Run.Wheel(Run.FrameOf("entity-name").Middle, -40f);

    /// <summary>Clicks an empty part of the panel, which leaves a field and does nothing else.</summary>
    public void ClickBeside()
    {
        var panel = Run.FrameOf("properties");
        ClickAt(new Vector2(panel.Middle.X, panel.Bottom - 20f));
    }
}
