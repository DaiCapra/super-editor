using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Commands;

public class SceneCommandsTests() : ProjectTests(CommandProject.Sample())
{
    /// <summary>A scene with a comment in every place one can be.</summary>
    private const string Commented = """
        // The yard.
        {
          /* Everything in it. */
          "entities": {
            // The way in.
            "gate": {
              // Hung a little high.
              "transform": {
                "position": [0, 0.1, 4], // from the ground
                // It leans.
                "scale": 2,
              },

              "opens": /* with a key */ "key", // for now
              // What's on it.
              "children": {
                "bell": { "sound": "bell.ogg" }, // rings
              },
            },
          },
        }

        """;

    [Fact]
    public void Changes_only_the_lines_of_the_value_in_a_file_full_of_comments()
    {
        using var project = TempProject.With(("yard", Commented));

        project.Commands().Does("scene set yard gate transform.position [1, 0, 2]");

        Assert.Equal(Commented.Replace("[0, 0.1, 4]", "[1, 0, 2]"), project.Read("yard"));
    }

    [Theory]
    [InlineData("scene set crypt door/handle transform.position [1, 0, 2]", "crypt: door/handle transform.position is [1, 0, 2].")]
    [InlineData("scene set crypt rules music.track \"music/a b.ogg\"", "crypt: rules music.track is \"music/a b.ogg\".")]
    [InlineData("scene set props/torch.prefab torch/flame pointLight.range 8", "props/torch.prefab: torch/flame pointLight.range is 8.")]
    [InlineData("scene set crypt spawn spawnPoint {\"team\": 1}", "crypt: spawn spawnPoint is {\"team\": 1}.")]
    [InlineData("scene unset crypt door/handle transform.scale", "crypt: door/handle transform.scale is no longer set.")]
    [InlineData("scene unset crypt lever opens", "crypt: lever opens is no longer set.")]
    [InlineData("scene set crypt torch-left flame/pointLight.range 9", "crypt: torch-left flame/pointLight.range is 9.")]
    public void Answers_in_one_line_that_says_what_the_value_is_now(string command, string answer)
    {
        Assert.Equal(answer, Project.Commands().Does(command).Text);
    }

    [Theory]
    [InlineData("scene set crypt door/handle transform.position [0.55, 1.1, 0.12]")]
    [InlineData("scene set crypt door/handle transform.position [0.550,1.10,0.12]")]
    [InlineData("scene set crypt door/handle transform {\"scale\": 0.12, \"position\": [0.55, 1.1, 0.12]}")]
    public void Says_so_and_records_nothing_when_the_value_is_already_that(string command)
    {
        Project.ChangesNothing(commands => Assert.Contains(" is already ", commands.Does(command).Text));
    }

    [Theory]
    [InlineData("scene set cript door model 1", "There's no scene cript. The project has crypt.")]
    [InlineData("scene set ../scenes/crypt door model 1", "There's no scene ../scenes/crypt. The project has crypt.")]
    [InlineData("scene set crypt door/handel model 1", "crypt has no entity door/handel. Under door it has handle and leaf.")]
    [InlineData("scene set crypt floor/crack model 1", "crypt has no entity floor/crack. Under floor it has nothing.")]
    [InlineData("scene set props/torch.prefab torch/wick model 1", "props/torch.prefab has no entity torch/wick. Under torch it has bracket and flame.")]
    [InlineData("scene set crypt torch-left/flame model 1", "crypt has no entity torch-left/flame. torch-left places the prefab props/torch.prefab, so what's under it is in that prefab. Name it there: props/torch.prefab torch/flame. To change it only here, write flame/ before its component on torch-left, such as flame/transform.")]
    [InlineData("scene set crypt \"door model 1", "\"door model 1 isn't a name in quotes. A name with a space in it is written like \"big door\".")]
    [InlineData("scene set crypt \"door\"s model 1", "\"door\"s isn't a name in quotes. A name with a space in it is written like \"big door\".")]
    [InlineData("scene set crypt door opensWith lever","lever isn't one JSON value. Text goes in double quotes, such as \"lever\", and three numbers are written [1, 0, 2].")]
    [InlineData("scene set crypt door transform.position [1, 0, 2] 3", "[1, 0, 2] 3 isn't one JSON value. Text goes in double quotes, such as \"lever\", and three numbers are written [1, 0, 2].")]
    [InlineData("scene set crypt door opensWith 1 // for now", "1 // for now isn't one JSON value. Text goes in double quotes, such as \"lever\", and three numbers are written [1, 0, 2].")]
    [InlineData("scene set crypt door opensWith \"\\ud800\"", "\"\\ud800\" isn't one JSON value. Text goes in double quotes, such as \"lever\", and three numbers are written [1, 0, 2].")]
    [InlineData("scene set crypt door children {}", "children isn't a component: it's where a scene file keeps the entities under another. Name one of those by its path, such as door/handle.")]
    [InlineData("scene set crypt door children.handle {}", "children isn't a component: it's where a scene file keeps the entities under another. Name one of those by its path, such as door/handle.")]
    [InlineData("scene unset crypt torch-left scene", "scene isn't a component: it's how a scene file says which scene is placed there. Name a component, such as transform.")]
    [InlineData("scene set crypt torch-left flame/scene \"props/torch\"", "flame/scene isn't a component: it's how a scene file says which scene is placed there. Name a component, such as transform.")]
    [InlineData("scene set crypt torch-left flame/children {}", "flame/children isn't a component: it's where a scene file keeps the entities under another. Name one of those by its path, such as door/handle.")]
    [InlineData("scene set crypt torch-left flam/pointLight.range 9", "crypt: torch-left places props/torch.prefab, which has no entity flam. From torch-left on it has bracket and flame.")]
    [InlineData("scene set crypt door leaf/model \"models/door.glb\"", "crypt: door places no scene, so there's no leaf in it to change. An entity of crypt itself is named by its path.")]
    [InlineData("scene set crypt torch-left flame//pointLight.range 9", "flame//pointLight.range doesn't name a value. A component's name comes first and a dot goes before each name in it, such as transform.position.")]
    [InlineData("scene set crypt door transform..x 1", "transform..x doesn't name a value. A component's name comes first and a dot goes before each name in it, such as transform.position.")]
    [InlineData("scene set crypt floor model.file 1", "entities.floor.model in content/scenes/crypt.scene isn't an object, so there's no file in it. Set it as a whole.")]
    [InlineData("scene unset crypt door/handle transform.rotation", "crypt: door/handle transform.rotation isn't set, so there's nothing to remove.")]
    public void Refuses_with_why_and_what_would_work_and_changes_nothing(string command, string why)
    {
        Project.RefusesAndChangesNothing(command, why);
    }

    [Fact]
    public void Changes_an_entity_inside_a_placed_scene_in_that_place_only()
    {
        using var project = TempProject.YardWithLamp("""
            {
              "entities": {
                // By the gate.
                "left": {
                  "scene": "props/lamp",
                  "children": { "moth": {} },
                },
                "right": { "scene": "props/lamp" },
              },
            }
            """);
        string before = project.Read("yard");
        string lamp = project.Read("props/lamp");
        var commands = project.Commands();

        commands.Does("scene set yard left flame/pointLight.range 9");
        commands.Does("scene set yard left flame/transform.scale 2");
        commands.Does("scene set yard left flame/transform.position [0, 3, 0]");

        Assert.Equal(
            before.Replace("      \"children\"", "      \"flame/pointLight\": { \"range\": 9 },\n      \"flame/transform\": { \"position\": [0, 3, 0], \"scale\": 2 },\n      \"children\""),
            project.Read("yard"));
        Assert.Equal(lamp, project.Read("props/lamp"));
        var session = project.Open();
        Assert.Empty(session.Problems);
        Assert.Equal("""{ "range": 9, "color": [1, 0.6, 0.2] }""", JsonValues.Spaced(session.Whole!.Scene.Find("left//flame")!.Components["pointLight"]));
        Assert.Equal("""{ "range": 6, "color": [1, 0.6, 0.2] }""", JsonValues.Spaced(session.Whole.Scene.Find("right//flame")!.Components["pointLight"]));

        // One that leads nowhere since the other scene changed can still be taken out.
        project.Write("props/lamp", lamp.Replace("flame", "fire"));
        Assert.StartsWith("yard: left places props/lamp, which has no entity flame.", commands.Refuses("scene set yard left flame/pointLight.range 7"));
        commands.Does("scene unset yard left flame/transform");
        commands.Does("scene unset yard left flame/pointLight");
        Assert.Equal(before, project.Read("yard"));
    }

    [Fact]
    public void Refuses_a_file_that_is_not_json_and_says_which_line_is_wrong()
    {
        using var project = new TempProject();
        string file = project.Write("yard", "{\n  \"entities\": {\n    \"gate\": {{ },\n  },\n}\n");
        string before = File.ReadAllText(file);

        string why = project.Commands().Refuses("scene set yard gate open true");

        Assert.StartsWith("content/scenes/yard.scene can't be read, so it has to be fixed by hand first. Line 3 ", why);
        Assert.Equal(before, File.ReadAllText(file));
    }

    [Fact]
    public void Replaces_a_text_with_a_broken_escape_in_it()
    {
        using var project = TempProject.With(("yard", """{ "entities": { "gate": { "sign": "\ud800" } } }"""));

        project.Commands().Does("scene set yard gate sign \"\\u0041\"");

        Assert.Equal("""{ "entities": { "gate": { "sign": "\u0041" } } }""", project.Read("yard"));
    }

    [Fact]
    public void Refuses_an_entity_that_is_in_the_file_twice()
    {
        using var project = TempProject.With(("yard", """{ "entities": { "gate": { "open": true }, "gate": {} } }"""));

        Assert.Equal(
            "entities.gate in content/scenes/yard.scene is there twice, so it isn't clear which is meant. Take one of them out by hand first.",
            project.Commands().Refuses("scene set yard gate open false"));
    }

    [Fact]
    public void Puts_a_new_value_of_a_transform_in_its_place_and_a_new_component_before_the_children()
    {
        using var project = TempProject.With(("yard", """
            {
              "entities": {
                "gate": {
                  "transform": {
                    "position": [0, 0, 4],
                    "scale": 2,
                  },
                  "children": {
                    "bell": {},
                  },
                },
              },
            }
            """));
        var commands = project.Commands();

        commands.Does("scene set yard gate transform.rotation [0, 90, 0]");
        commands.Does("scene set yard gate open true");

        Assert.Equal("""
            {
              "entities": {
                "gate": {
                  "transform": {
                    "position": [0, 0, 4],
                    "rotation": [0, 90, 0],
                    "scale": 2,
                  },
                  "open": true,
                  "children": {
                    "bell": {},
                  },
                },
              },
            }
            """, project.Read("yard"));
    }

    [Fact]
    public void Undoing_a_value_whose_component_was_new_takes_the_component_away_again()
    {
        var before = Project.Files();
        var commands = Project.Commands();

        commands.Does("scene set crypt rules transform.position [1, 0, 2]");
        Assert.True(Project.Open().Scene!.Find("rules")!.Has(SceneTransform.Component));
        commands.Does("undo");

        Assert.Equal(before, Project.Files());
    }

    [Fact]
    public void Undo_puts_every_byte_back_after_any_component_of_the_sample_is_removed()
    {
        var before = Project.Files();
        var commands = Project.Commands();
        foreach (string scene in new[] { "crypt", "props/torch.prefab" })
        {
            string file = Path.GetRelativePath(Project.Root, Project.FileOf(scene)).Replace('\\', '/');
            var open = SceneSession.Start(Project.FileOf(scene));
            foreach (var row in open.Rows)
            {
                foreach (string component in open.Scene!.Find(row.Path)!.Components.Keys)
                {
                    commands.Does($"scene unset {scene} {row.Path} {component}");
                    commands.Does("undo");
                    Assert.True(before[file] == Project.Files()[file], $"{scene} {row.Path} {component}");
                }
            }
        }
    }

    [Fact]
    public void Names_with_spaces_are_written_in_quotes()
    {
        using var project = TempProject.With(("back yard", """{ "entities": { "big gate": { "children": { "bell": {} } } } }"""));
        string scene = CommandArguments.Written("back yard");
        string entity = CommandArguments.Written("big gate/bell");

        var result = project.Commands().Does($"scene set {scene} {entity} loud true");

        Assert.Equal("\"back yard\"", scene);
        Assert.Equal("back yard: big gate/bell loud is true.", result.Text);
        Assert.True(project.Open().Scene!.Find("big gate/bell")!.Has("loud"));
    }

    [Theory]
    [InlineData("door/handle", "door/handle")]
    [InlineData("", "\"\"")]
    [InlineData("\"odd\"", "\"\\\"odd\\\"\"")]
    [InlineData("tür links", "\"tür links\"")]
    public void A_name_that_is_written_as_an_argument_is_read_back_as_it_was(string name, string written)
    {
        Assert.Equal(written, CommandArguments.Written(name));

        var arguments = new CommandArguments(new ListedCommand("test"), $"{written} and more");
        Assert.Equal(name, arguments.Next());
        Assert.Equal("and more", arguments.Rest());
    }
}
