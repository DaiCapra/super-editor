using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Commands;

/// <summary>The commands that add, move, rename and remove whole entities.</summary>
public class SceneTreeCommandsTests() : ProjectTests(TempProject.With(("yard", Yard)))
{
    private const string Yard = """
        // The yard.
        {
          "entities": {
            // The way in.
            // It sticks.
            "gate": {
              "opensWith": ["lever", "gate/bell"], // either
              "children": {
                "bell": { "sound": "bell.ogg" }, // rings
              },
            }, // from the shop

            /* Beside the gate. */
            "lever": {
              "opens": "gate",
              "note": "the gate is heavy",
              "rope": { "ends": [{ "at": "gate/bell" }, { "at": "lever" }] },
            },

            // Only grass.
            "zone": {},
          },
        }

        """;

    [Fact]
    public void Adds_an_entity_among_its_siblings_by_name()
    {
        var commands = Project.Commands();

        Assert.Equal("yard: gate/arch is added.", commands.Does("scene add yard gate/arch").Text);
        commands.Does("scene add yard hut { \"model\": \"hut.glb\" }");
        commands.Does("scene add yard zone/tree-10 {}");
        commands.Does("scene add yard zone/tree-9 {}");

        Assert.Equal(
            Yard
                .Replace("        \"bell\"", "        \"arch\": { \"transform\": {} },\n        \"bell\"")
                .Replace("    /* Beside", "    \"hut\": { \"model\": \"hut.glb\" },\n    /* Beside")
                .Replace("\"zone\": {}", "\"zone\": { \"children\": { \"tree-9\": {}, \"tree-10\": {} } }"),
            Project.Read("yard"));
    }

    [Fact]
    public void Adds_the_first_entity_of_a_scene()
    {
        using var project = TempProject.With(("yard", "{\n}\n"));

        project.Commands().Does("scene add yard gate");

        Assert.NotNull(project.Open().Scene!.Find("gate"));
        project.Commands().Does("undo");
        Assert.Equal("{\n}\n", project.Read("yard"));
    }

    [Fact]
    public void Places_a_scene_on_an_entity_that_can_be_moved()
    {
        using var project = CommandProject.Sample();

        Assert.Equal("crypt: walls/lamp is added and places props/torch.prefab.", project.Commands().Does("scene place crypt props/torch.prefab walls/lamp").Text);

        var lamp = project.Open().Scene!.Find("walls/lamp")!;
        Assert.Equal("props/torch.prefab", lamp.PlacedScene);
        Assert.Equal("{}", lamp.Components["transform"].GetRawText());
    }

    [Fact]
    public void Copies_an_entity_with_what_is_under_it_and_the_copy_names_its_own_parts()
    {
        var commands = Project.Commands();

        Assert.Equal("yard: gate-2 is added, a copy of gate.", commands.Does("scene copy yard gate gate-2").Text);

        var scene = Project.Open().Scene!;
        Assert.Equal("""["lever", "gate-2/bell"]""", scene.Find("gate-2")!.Components["opensWith"].GetRawText());
        Assert.Equal("\"bell.ogg\"", scene.Find("gate-2/bell")!.Components["sound"].GetRawText());
        Assert.Equal("""["lever", "gate/bell"]""", scene.Find("gate")!.Components["opensWith"].GetRawText());
        Assert.Equal("\"gate\"", scene.Find("lever")!.Components["opens"].GetRawText());

        // The comments for the first one say nothing of the copy, and everything else in the file is as it was.
        string text = Project.Read("yard");
        int copy = text.IndexOf("    \"gate-2\"", StringComparison.Ordinal);
        int next = text.IndexOf("    /* Beside", StringComparison.Ordinal);
        Assert.Equal(Yard, text[..copy] + text[next..]);
        Assert.DoesNotContain("It sticks", text[copy..next]);

        commands.Does("undo");
        Assert.Equal(Yard, Project.Read("yard"));
    }

    [Fact]
    public void Copies_an_entity_to_another_parent_and_even_under_itself()
    {
        var commands = Project.Commands();

        commands.Does("scene copy yard gate zone/gate");
        commands.Does("scene copy yard gate gate/small");

        var scene = Project.Open().Scene!;
        Assert.Equal("""["lever", "zone/gate/bell"]""", scene.Find("zone/gate")!.Components["opensWith"].GetRawText());
        Assert.Equal("""["lever", "gate/small/bell"]""", scene.Find("gate/small")!.Components["opensWith"].GetRawText());
        Assert.NotNull(scene.Find("gate/small/bell"));
        Assert.Null(scene.Find("gate/small/small"));
        commands.Does("undo");
        commands.Does("undo");
        Assert.Equal(Yard, Project.Read("yard"));
    }

    [Fact]
    public void Says_which_entity_has_another_path_after_it_and_after_its_undo_and_redo()
    {
        var commands = Project.Commands();
        var moved = new EntityMove("yard", "gate/bell", "zone/bell");

        Assert.Equal(moved, commands.Does("scene move yard gate/bell zone").Moved);

        // An editor that's started later knows it too, as the journal has it.
        Assert.Equal(moved.Back(), Project.Commands().Does("undo").Moved);
        Assert.Equal(moved, Project.Commands().Does("redo").Moved);
        Assert.Equal(new EntityMove("yard", "gate", "door"), commands.Does("scene rename yard gate door").Moved);
        Assert.Null(commands.Does("scene remove yard lever").Moved);
        Assert.Null(commands.Does("undo").Moved);
    }

    [Fact]
    public void Removes_an_entity_with_the_comments_written_for_it_and_says_what_still_names_it()
    {
        string answer = Project.Commands().Does("scene remove yard gate").Text;

        Assert.Equal("yard: gate is removed. lever opens and lever rope.ends still name it.", answer);
        string text = Project.Read("yard");
        Assert.StartsWith("// The yard.\n{\n  \"entities\": {\n\n    /* Beside the gate. */\n    \"lever\": {", text);
    }

    [Fact]
    public void Removes_several_entities_as_one_command_or_none_of_them()
    {
        var commands = Project.Commands();
        string before = Project.Read("yard");

        Assert.Equal("yard has no entity nothing. At its top it has gate, lever and zone.", commands.Refuses("scene remove yard [\"lever\", \"nothing\"]"));
        Assert.Equal(before, Project.Read("yard"));

        // One under another of them goes with that one.
        Assert.Equal("yard: gate and zone are removed. lever opens and lever rope.ends still name them.", commands.Does("scene remove yard [\"gate/bell\", \"gate\", \"zone\"]").Text);
        commands.Does("undo");
        Assert.Equal(before, Project.Read("yard"));
    }

    [Fact]
    public void Removing_the_last_child_takes_the_place_for_children_too()
    {
        Project.Commands().Does("scene remove yard gate/bell");

        Assert.DoesNotContain("children", Project.Read("yard"));
        Project.Commands().Does("undo");
        Assert.Equal(Yard, Project.Read("yard"));
    }

    [Fact]
    public void Renames_an_entity_and_what_names_it_and_changes_nothing_else()
    {
        string answer = Project.Commands().Does("scene rename yard gate arch").Text;

        Assert.Equal("yard: gate is arch now. arch opensWith, lever opens and lever rope.ends named it, and do by its new path.", answer);
        Assert.Equal(
            Yard.Replace("\"gate\"", "\"arch\"").Replace("\"gate/bell\"", "\"arch/bell\""),
            Project.Read("yard"));
    }

    [Fact]
    public void Moves_an_entity_with_its_comments_and_what_names_it_follows()
    {
        string answer = Project.Commands().Does("scene move yard lever gate").Text;

        Assert.Equal("yard: lever is gate/lever now. gate opensWith and gate/lever rope.ends named it, and do by its new path.", answer);
        Assert.Equal(
            """
            // The yard.
            {
              "entities": {
                // The way in.
                // It sticks.
                "gate": {
                  "opensWith": ["gate/lever", "gate/bell"], // either
                  "children": {
                    "bell": { "sound": "bell.ogg" }, // rings
                    /* Beside the gate. */
                    "lever": {
                      "opens": "gate",
                      "note": "the gate is heavy",
                      "rope": { "ends": [{ "at": "gate/bell" }, { "at": "gate/lever" }] },
                    },
                  },
                }, // from the shop


                // Only grass.
                "zone": {},
              },
            }

            """,
            Project.Read("yard"));
    }

    [Fact]
    public void Moves_an_entity_to_the_top_of_the_scene()
    {
        Assert.Equal(
            "yard: gate/bell is bell now. gate opensWith and lever rope.ends named it, and do by its new path.",
            Project.Commands().Does("scene move yard gate/bell /").Text);

        Assert.Contains("    \"bell\": { \"sound\": \"bell.ogg\" }, // rings\n", Project.Read("yard"));
        Assert.DoesNotContain("children", Project.Read("yard"));
    }

    [Theory]
    [InlineData("scene add crypt door", "crypt has an entity door already. Give this one another name.")]
    [InlineData("scene add crypt gate/handle", "crypt has no entity gate. At its top it has Camera, door, floor, lever, pillars, rules, sarcophagus, spawn, torch-left, torch-right and walls.")]
    [InlineData("scene add crypt torch-left/smoke/puff", "crypt has no entity torch-left/smoke. torch-left places the prefab props/torch.prefab, so what's under it is in that prefab. Name it there: props/torch.prefab torch/smoke.")]
    [InlineData("scene add crypt door/", "door/ isn't an entity's path, which is names with a slash between them, such as door/handle.")]
    [InlineData("scene add crypt /door", "/door isn't an entity's path, which is names with a slash between them, such as door/handle.")]
    [InlineData("scene add crypt gate [1]", "[1] isn't an entity's components, which are one JSON object, such as { \"transform\": {} }.")]
    [InlineData("scene add crypt gate {} {}", "{} {} isn't an entity's components, which are one JSON object, such as { \"transform\": {} }.")]
    [InlineData("scene add crypt gate {\"children\": 3}", "Entities are written as an object, with each entity under its name.")]
    [InlineData("scene add crypt gate {\"children\": {\"lamp\": {\"scene\": \"props/lamp\"}}}", "There's no scene props/lamp. The project has crypt.")]
    [InlineData("scene add props/torch.prefab torch/room {\"scene\": \"crypt\"}", "props/torch.prefab is a prefab, which can only have other prefabs placed in it, and crypt is a scene. prefab convert makes it one.")]
    [InlineData("scene add crypt gate {\"prefab\": \"props/torch\", \"flam/pointLight\": {}}", "\"flam/pointLight\" changes \"flam\" in props/torch.prefab, which has no entity there.")]
    [InlineData("scene add crypt gate {\"leaf/model\": \"models/door.glb\", \"children\": {\"leaf\": {}}}", "\"leaf/model\" changes \"leaf\" in a placed scene, and this entity places none.")]
    [InlineData("scene add crypt gate {\"prefab\": \"props/torch\", \"children\": {\"flame\": {}}}", "\"flame\" is in props/torch.prefab already. To change it here, write its path before the component, as in \"flame/transform\".")]
    [InlineData("scene add crypt torch-left/flame", "crypt: torch-left places props/torch.prefab, which has an entity flame there already. Give this one another name.")]
    [InlineData("scene copy crypt door torch-left/bracket", "crypt: torch-left places props/torch.prefab, which has an entity bracket there already. Give this one another name.")]
    [InlineData("scene place crypt props/torch.prefab torch-left/bracket", "crypt: torch-left places props/torch.prefab, which has an entity bracket there already. Give this one another name.")]
    [InlineData("scene remove crypt \"\"", "\"\" isn't an entity's path, which is names with a slash between them, such as door/handle.")]
    [InlineData("scene place crypt props/lamp lamp", "There's no scene props/lamp. The project has crypt.")]
    [InlineData("scene place crypt crypt again", "crypt can't be placed in itself, as that would never end.")]
    [InlineData("scene place props/torch.prefab crypt torch/room", "props/torch.prefab is a prefab, which can only have other prefabs placed in it, and crypt is a scene. prefab convert makes it one.")]
    [InlineData("scene place props/torch.prefab props/torch.prefab torch/room", "props/torch.prefab can't be placed in itself, as that would never end.")]
    [InlineData("scene place crypt crypt room", "crypt can't be placed in itself, as that would never end.")]
    [InlineData("scene place crypt props/torch.prefab door", "crypt has an entity door already. Give this one another name.")]
    [InlineData("scene remove crypt gate", "crypt has no entity gate. At its top it has Camera, door, floor, lever, pillars, rules, sarcophagus, spawn, torch-left, torch-right and walls.")]
    [InlineData("scene remove crypt torch-left/flame", "crypt has no entity torch-left/flame. torch-left places the prefab props/torch.prefab, so what's under it is in that prefab. Name it there: props/torch.prefab torch/flame. To change it only here, write flame/ before its component on torch-left, such as flame/transform.")]
    [InlineData("scene rename crypt door lever", "crypt has an entity lever already. Give this one another name.")]
    [InlineData("scene rename crypt door door", "crypt has an entity door already. Give this one another name.")]
    [InlineData("scene rename crypt door walls/door", "walls/door can't be a name, as a slash goes between the names in a path. scene move puts an entity under another one.")]
    [InlineData("scene rename crypt door \"\"", "An entity needs a name.")]
    [InlineData("scene move crypt door /", "crypt: door is at the top already.")]
    [InlineData("scene move crypt door/handle door", "crypt: door/handle is under door already.")]
    [InlineData("scene move crypt door door", "door can't go under itself.")]
    [InlineData("scene move crypt door door/handle", "door can't go under door/handle, which is under it.")]
    [InlineData("scene move crypt door gate", "crypt has no entity gate. At its top it has Camera, door, floor, lever, pillars, rules, sarcophagus, spawn, torch-left, torch-right and walls.")]
    [InlineData("scene move crypt door torch-left/flame", "crypt has no entity torch-left/flame. torch-left places the prefab props/torch.prefab, so what's under it is in that prefab. Name it there: props/torch.prefab torch/flame. To change it only here, write flame/ before its component on torch-left, such as flame/transform.")]
    [InlineData("scene describe cript", "There's no scene cript. The project has crypt.")]
    public void Refuses_with_why_and_what_would_work_and_changes_nothing(string command, string why)
    {
        using var project = CommandProject.Sample();

        project.RefusesAndChangesNothing(command, why);
    }

    [Fact]
    public void Refuses_a_name_that_is_taken_where_an_entity_would_go()
    {
        using var project = TempProject.With(("yard", """{ "entities": { "bell": {}, "gate": { "children": { "bell": {} } } } }"""));

        Assert.Equal("yard has an entity gate/bell already. Give this one another name.", project.Commands().Refuses("scene move yard bell gate"));
    }

    [Fact]
    public void Refuses_a_name_that_the_scene_an_entity_is_put_beside_has_already()
    {
        using var project = TempProject.YardWithLamp("""{ "entities": { "flame": {}, "lamp": { "scene": "props/lamp", "children": { "moth": {} } } } }""");
        const string Why = "yard: lamp places props/lamp, which has an entity flame there already. Give this one another name.";

        project.RefusesAndChangesNothing("scene move yard flame lamp", Why);
        project.RefusesAndChangesNothing("scene rename yard lamp/moth flame", Why);

        // The lamp's own name is no part of what's under it, as it's this entity.
        project.Commands().Does("scene rename yard lamp/moth post");
        Assert.Empty(project.Open().Problems);
    }

    [Fact]
    public void Says_what_an_entity_in_a_placed_scene_is_called_there()
    {
        using var project = TempProject.YardWithLamp("""{ "entities": { "lamp": { "scene": "props/lamp" } } }""");

        project.RefusesAndChangesNothing(
            "scene remove yard lamp/flame",
            "yard has no entity lamp/flame. lamp places the scene props/lamp, so what's under it is in that scene. Name it there: props/lamp post/flame. To change it only here, write flame/ before its component on lamp, such as flame/transform.");
        project.RefusesAndChangesNothing(
            "scene remove yard lamp/smoke",
            "yard has no entity lamp/smoke. lamp places the scene props/lamp, so what's under it is in that scene. Name it there: props/lamp post/smoke.");
    }

    [Fact]
    public void Finds_a_scene_that_is_placed_through_another_one()
    {
        using var project = TempProject.With(
            ("a", """{ "entities": { "b": { "scene": "b" }, "lost": { "scene": "gone" } } }"""),
            ("b", """{ "entities": { "x": { "children": { "c": { "scene": "c" } } } } }"""),
            ("c", """{ "entities": {} }"""));

        Assert.StartsWith("a has c placed in it", project.Commands().Refuses("scene place c a room"));
        project.Commands().Does("scene place a c another");
    }

    [Theory]
    [InlineData("scene remove {0} {1}")]
    [InlineData("scene rename {0} {1} zz")]
    [InlineData("scene rename {0} {1} \"0 \\\" ü\"")]
    [InlineData("scene add {0} {1}/new")]
    [InlineData("scene move {0} {1} {2}")]
    public void Undo_puts_every_byte_back_for_any_entity_and_redo_makes_the_change_again(string command)
    {
        using var project = CommandProject.Sample();
        project.Write("yard", Yard);
        project.Write("tight", Yard.Replace("\n", "\r\n").Replace("},\r\n  },", "}\r\n  }"));
        var before = project.Files();
        var commands = project.Commands();
        int ran = 0;
        foreach (string scene in new[] { "crypt", "props/torch.prefab", "yard", "tight" })
        {
            var open = SceneSession.Start(project.FileOf(scene));
            string[] entities = [.. open.Rows.Select(row => row.Path)];
            foreach (string entity in entities)
            {
                if (command.Contains("remove") && scene.EndsWith(".prefab", StringComparison.Ordinal) && !entity.Contains('/'))
                {
                    // A prefab always has the one at its top.
                    continue;
                }

                string[] parents = command.Contains("{2}") ? ["/", ran % 4 < 2 ? entities[0] : entities[^1]] : [""];
                foreach (string parent in parents)
                {
                    string line = string.Format(System.Globalization.CultureInfo.InvariantCulture, command, scene, entity, parent);
                    if (!commands.Run(line).Ok)
                    {
                        // Such as a parent that's the entity itself. What's refused has a test of its own.
                        Assert.NotEqual("", parent);
                        continue;
                    }

                    var after = project.Files();
                    Assert.True(IsWhole(project, scene, entities.Length + (command.Contains("add") ? 1 : 0), whole: !command.Contains("remove")), line);
                    commands.Does("undo");
                    Assert.True(before[NameOf(scene)] == project.Files()[NameOf(scene)], line);
                    commands.Does("redo");
                    Assert.True(after[NameOf(scene)] == project.Files()[NameOf(scene)], line);
                    commands.Does("undo");
                    ran++;
                }
            }
        }

        Assert.InRange(ran, 20, 200);
        Assert.Equal(before, project.Files());
    }

    [Fact]
    public void Undo_keeps_what_was_changed_around_an_entity_since_it_was_removed()
    {
        Project.Commands("daniel").Does("scene remove yard lever");
        Project.Commands("claude").Does("scene set yard gate open true");
        Project.Commands("claude").Does("scene add yard well");

        Project.Commands("daniel").Does("undo");

        string text = Project.Read("yard");
        Assert.Contains("    /* Beside the gate. */\n    \"lever\": {\n      \"opens\": \"gate\",", text);
        var scene = Project.Open().Scene!;
        Assert.Equal(["gate", "lever", "well", "zone"], scene.Entities.Select(entity => entity.Name).Order());
        Assert.True(scene.Find("gate")!.Has("open"));
    }

    [Fact]
    public void Undo_refuses_when_a_renamed_entity_is_gone_or_its_old_name_is_taken()
    {
        Project.Commands("daniel").Does("scene rename yard zone field");
        Project.Commands("claude").Does("scene add yard zone");
        string before = Project.Read("yard");

        Assert.Equal(
            "Can't undo scene rename yard zone field: entities.zone in content/scenes/yard.scene was changed since, by claude with scene add yard zone.",
            Project.Commands("daniel").Refuses("undo"));
        Assert.Equal(before, Project.Read("yard"));

        Project.Commands("claude").Does("undo");
        Project.Commands("claude").Does("scene remove yard field");
        Assert.Equal(
            "Can't undo scene rename yard zone field: entities.field in content/scenes/yard.scene was changed since, by claude with scene remove yard field.",
            Project.Commands("daniel").Refuses("undo"));

        Project.Commands("claude").Does("undo");
        Project.Commands("daniel").Does("undo");
        Assert.Equal(Yard, Project.Read("yard"));
    }

    [Fact]
    public void Undoing_a_rename_keeps_what_was_changed_in_the_entity_since()
    {
        Project.Commands("daniel").Does("scene rename yard zone field");
        Project.Commands("claude").Does("scene set yard field model \"grass.glb\"");

        Project.Commands("daniel").Does("undo");

        Assert.Equal(Yard.Replace("\"zone\": {}", "\"zone\": { \"model\": \"grass.glb\" }"), Project.Read("yard"));
    }

    [Fact]
    public void Describe_answers_with_the_tree_and_what_is_wrong()
    {
        using var project = TempProject.With(("yard", """{ "entities": { "lamp": { "scene": "gone" }, "gate": { "children": { "bell": { "loud": true } } } } }"""));

        string[] lines = project.Commands().Does("scene describe yard").Text.Split('\n');

        Assert.Equal(["yard", "  gate", "    bell: loud true", "  lamp: scene \"gone\""], lines[..4]);
        Assert.Contains("yard.scene:1: \"lamp\" places gone, which isn't among the scenes.", lines);
    }

    /// <summary>Whether a scene reads without a problem and, when nothing was taken out, has this many entities.</summary>
    private static bool IsWhole(TempProject project, string scene, int entities, bool whole)
    {
        var open = SceneSession.Start(project.FileOf(scene));
        return JsonText.Get(project.Read(scene), []) is not null && open.Scene is { } read && open.Problems.Count == 0 && (!whole || read.All.Count == entities);
    }

    /// <summary>What a scene's or a prefab's file is called among those of the project.</summary>
    private static string NameOf(string scene) => scene.EndsWith(".prefab", StringComparison.Ordinal) ? $"content/prefabs/{scene}" : $"content/scenes/{scene}.scene";
}
