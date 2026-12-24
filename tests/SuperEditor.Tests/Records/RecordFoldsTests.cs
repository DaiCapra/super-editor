using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Forms;

namespace SuperEditor.Tests.Records;

/// <summary>What keeps a form quick to read: groups, fields that only show when they apply, folding, and lists in order.</summary>
public class RecordFoldsTests
{
    private const string Traps = """
        {
          "type": "object",
          "properties": {
            "id": { "type": "string" },
            "kind": { "enum": ["dart", "pit", "flame"] },
            "range": { "type": "integer", "default": 5, "maximum": 9, "x-super": { "group": "Aim", "showIf": { "field": "kind", "is": ["dart", "flame"] } } },
            "depth": { "type": "number", "default": 2, "x-super": { "showIf": { "field": "kind", "is": ["pit"] } } },
            "armed": { "type": "boolean", "default": true },
            "delay": { "type": "number", "default": 1, "x-super": { "group": "Aim", "showIf": { "field": "armed", "is": [true] } } },
            "odd": { "type": "integer", "default": 0, "x-super": { "showIf": { "field": "nothing", "is": [1] } } },
            "newer": { "type": "integer", "default": 0, "x-super": { "showIf": "kind == pit", "group": 4, "sparkle": true } },
            "target": { "type": "string", "x-super": { "group": "Aim" } },
            "steps": {
              "type": "array", "default": [],
              "items": {
                "type": "object",
                "properties": {
                  "does": { "enum": ["wait", "fire"] },
                  "for": { "type": "integer", "default": 1, "maximum": 9, "x-super": { "showIf": { "field": "does", "is": ["wait"] } } },
                  "tags": { "type": "array", "default": [], "items": { "type": "string" } }
                },
                "required": ["does"]
              }
            }
          },
          "required": ["id", "kind", "target"]
        }
        """;

    private static RecordHost Trap(string json, ICommandRunner? commands = null) => RecordHost.Start("traps/a", commands, project =>
    {
        string content = Path.Combine(project.Root, "content");
        TempFolder.Write(Path.Combine(content, "traps", "a.json"), json);
        TempFolder.Write(Path.Combine(content, "traps", "b.json"), """{ "id": "b", "kind": "pit", "target": "feet", "range": 3 }""");
        TempFolder.Write(Path.Combine(content, ".schemas", "traps.schema.json"), Traps);
    });

    private static string Text(RecordHost host) => File.ReadAllText(Path.Combine(host.Project.Root, "content", "traps", "a.json"));

    private static void Drag(RecordHost host, string from, string to)
    {
        host.Run.Input.MoveMouse(RunHelp.Middle(host.Run.FrameOf("move:" + from)));
        host.Run.Ticks(1);
        host.Run.Input.Hold(MouseButton.Left);
        host.Run.Ticks(1);
        var end = RunHelp.Middle(host.Run.FrameOf("move:" + to));
        host.Run.Input.MoveMouse(end - new Vector2(0f, 6f));
        host.Run.Ticks(1);
        host.Run.Input.MoveMouse(end);
        host.Run.Ticks(2);
        host.Release();
    }

    [Fact]
    public void A_field_shows_only_while_it_applies_and_its_value_stays()
    {
        using var host = Trap("""{ "id": "a", "kind": "dart", "target": "chest", "range": 7 }""");
        Assert.True(host.Has("edit:range"));
        Assert.False(host.Has("field:depth"));
        Assert.False(host.Has("unused"));

        host.Pick("kind", "pit");
        Assert.True(host.Has("edit:depth"));
        Assert.False(host.Has("edit:range"));

        // The value is still in the file, so the form says so, and it can be taken out.
        Assert.Contains("\"range\": 7", Text(host));
        Assert.True(host.Has("unused"));
        Assert.True(host.Has("field:range"));
        host.Click("reset:range");
        Assert.DoesNotContain("range", Text(host));
        Assert.False(host.Has("unused"));

        host.Pick("kind", "flame");
        Assert.Equal("5", host.Value("range"));
    }

    [Fact]
    public void A_condition_reads_the_default_and_one_that_says_nothing_is_ignored()
    {
        using var host = Trap("""{ "id": "a", "kind": "pit", "target": "chest" }""", new NotingRunner());
        Assert.True(host.Has("edit:delay"));
        Assert.True(host.Has("edit:odd"));
        Assert.True(host.Has("edit:newer"));

        host.Rewrite("../traps/a", "\"pit\"", "\"pit\", \"armed\": false");
        Assert.False(host.Has("edit:delay"));
    }

    [Fact]
    public void A_field_shows_while_the_selected_records_differ_in_what_decides_it()
    {
        using var host = Trap("""{ "id": "a", "kind": "dart", "target": "chest", "range": 7 }""", new NotingRunner());
        host.Run.Game.Records.PickAll(["content/traps/a.json", "content/traps/b.json"]);
        host.Run.Ticks(3);

        Assert.True(host.Has("edit:range"));
        Assert.True(host.Has("edit:depth"));
    }

    [Fact]
    public void A_group_has_its_fields_under_one_heading_and_folds_in_every_record_of_the_catalog()
    {
        using var host = Trap("""{ "id": "a", "kind": "dart", "target": "chest" }""", new NotingRunner());
        float heading = host.Run.FrameOf("group:/Aim").Y;
        Assert.True(host.Run.FrameOf("field:steps").Y < heading);
        Assert.All(["range", "delay", "target"], field => Assert.True(host.Run.FrameOf("field:" + field).Y > heading));
        Assert.Single(host.Run.ShownText, shown => shown.Text == "Aim");

        host.Click("group:/Aim");
        Assert.False(host.Has("field:target"));
        host.Run.Game.Records.Reveal("traps/b");
        host.Run.Ticks(3);
        Assert.False(host.Has("field:target"));
        Assert.True(host.Has("group:/Aim"));

        host.Click("group:/Aim");
        Assert.True(host.Has("field:target"));
    }

    [Fact]
    public void A_folded_group_says_that_something_in_it_is_missing()
    {
        using var host = Trap("""{ "id": "a", "kind": "dart" }""", new NotingRunner());
        host.Click("group:/Aim");
        Assert.True(host.Has("refused:/Aim"));
    }

    [Fact]
    public void Folding_finishes_what_is_being_typed()
    {
        var commands = new NotingRunner();
        using var host = Trap("""{ "id": "a", "kind": "dart", "target": "chest" }""", commands);
        host.Type("range", "8");
        host.Click("group:/Aim");
        Assert.Equal(["set traps/a range 8"], commands.Lines);
    }

    [Fact]
    public void A_list_folds_to_one_line()
    {
        using var host = Trap("""{ "id": "a", "kind": "dart", "target": "chest", "steps": [{ "does": "fire", "tags": ["x"] }, { "does": "wait", "tags": ["y"] }] }""", new NotingRunner());

        // The items are alike, so a list in one of them folds in them all.
        host.Click("fold:steps[1].tags");
        Assert.False(host.Has("edit:steps[0].tags[0]"));
        Assert.False(host.Has("edit:steps[1].tags[0]"));

        host.Click("fold:steps");
        Assert.False(host.Has("field:steps[0]"));
        Assert.Contains(host.Run.ShownText, shown => shown.Text.StartsWith("""[{"does":"fire",""", StringComparison.Ordinal));
        host.Click("fold:steps");
        Assert.True(host.Has("field:steps[0]"));
    }

    [Fact]
    public void What_is_folded_is_kept_for_the_next_run()
    {
        var kept = new FoldedParts();
        int saves = 0;
        var folds = new FormFolds(kept, () => saves++, "C:/crypt");
        folds.Toggle("items", "steps[2].tags");

        Assert.Equal(1, saves);
        Assert.True(new FormFolds(kept, project: "C:/crypt").Folded("items", "steps[0].tags"));
        Assert.False(new FormFolds(kept, project: "C:/reef").Folded("items", "steps[0].tags"));
        Assert.False(folds.Folded("traps", "steps[0].tags"));

        folds.Toggle("items", "steps[0].tags");
        Assert.Empty(kept.Parts);
    }

    [Fact]
    public void An_item_of_a_list_is_dragged_to_another_place_with_its_comment()
    {
        const string before = """
            {
              "id": "a",
              "kind": "dart",
              "target": "chest",
              "steps": [
                { "does": "wait", "for": 3 }, // Let them come in.
                { "does": "fire" },
                { "does": "wait" }
              ]
            }
            """;
        using var host = Trap(before.ReplaceLineEndings("\n"));

        Drag(host, "steps[0]", "steps[1]");
        Assert.Contains("""
              "steps": [
                { "does": "fire" },
                { "does": "wait", "for": 3 }, // Let them come in.
                { "does": "wait" }
              ]
            """.ReplaceLineEndings("\n"), Text(host));

        host.PressWithControl(Key.Z);
        Assert.Equal(before.ReplaceLineEndings("\n"), Text(host));
    }

    [Fact]
    public void Items_move_both_ways_and_not_into_another_list()
    {
        var commands = new NotingRunner();
        using var host = Trap("""{ "id": "a", "kind": "dart", "target": "chest", "steps": [{ "does": "fire", "tags": ["x", "y", "z"] }, { "does": "fire", "tags": ["p", "q"] }] }""", commands);

        Drag(host, "steps[0].tags[2]", "steps[0].tags[0]");
        Drag(host, "steps[0].tags[0]", "steps[1].tags[1]");
        RunHelp.ClickAt(host.Run, RunHelp.Middle(host.Run.FrameOf("move:steps[1].tags[0]")), MouseButton.Right);
        RunHelp.ClickAt(host.Run, RunHelp.Middle(host.Run.Elements.Single(element => element.Role == UiRole.MenuItem && element.Label == "Move down").Frame));

        Assert.Equal(
        [
            """set traps/a steps [{ "does": "fire", "tags": ["z", "x", "y"] }, { "does": "fire", "tags": ["p", "q"] }]""",
            """set traps/a steps [{ "does": "fire", "tags": ["x", "y", "z"] }, { "does": "fire", "tags": ["q", "p"] }]""",
        ], commands.Lines);
    }

    [Fact]
    public void A_field_of_an_item_shows_only_while_it_applies_there()
    {
        using var host = Trap("""{ "id": "a", "kind": "dart", "target": "chest", "steps": [{ "does": "fire", "for": 4 }, { "does": "wait" }] }""", new NotingRunner());
        Assert.False(host.Has("edit:steps[0].for"));
        Assert.True(host.Has("reset:steps[0].for"));
        Assert.True(host.Has("edit:steps[1].for"));
    }
}
