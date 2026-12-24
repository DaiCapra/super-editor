using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Commands;

public class SceneCommandsTests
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
        using var project = new TempProject();
        project.Write("yard", Commented);

        project.Commands().Does("scene set yard gate transform.position [1, 0, 2]");

        Assert.Equal(Commented.Replace("[0, 0.1, 4]", "[1, 0, 2]"), File.ReadAllText(project.FileOf("yard")));
    }

    [Theory]
    [InlineData("scene set crypt door/handle transform.position [1, 0, 2]", "crypt: door/handle transform.position is [1, 0, 2].")]
    [InlineData("scene set crypt rules music.track \"music/a b.ogg\"", "crypt: rules music.track is \"music/a b.ogg\".")]
    [InlineData("scene set props/torch flame light.range 8", "props/torch: flame light.range is 8.")]
    [InlineData("scene set crypt spawn spawn-point {\"team\": 1}", "crypt: spawn spawn-point is {\"team\": 1}.")]
    [InlineData("scene unset crypt door/handle transform.scale", "crypt: door/handle transform.scale is no longer set.")]
    [InlineData("scene unset crypt lever opens", "crypt: lever opens is no longer set.")]
    public void Answers_in_one_line_that_says_what_the_value_is_now(string command, string answer)
    {
        using var project = CommandProject.Sample();

        Assert.Equal(answer, project.Commands().Does(command).Text);
    }

    [Theory]
    [InlineData("scene set crypt door/handle transform.position [0.55, 1.1, 0.12]")]
    [InlineData("scene set crypt door/handle transform.position [0.550,1.10,0.12]")]
    [InlineData("scene set crypt door/handle transform {\"scale\": 0.12, \"position\": [0.55, 1.1, 0.12]}")]
    public void Says_so_and_records_nothing_when_the_value_is_already_that(string command)
    {
        using var project = CommandProject.Sample();
        var before = project.Files();

        var result = project.Commands().Does(command);

        Assert.Contains(" is already ", result.Text);
        Assert.Equal(before, project.Files());
        Assert.False(File.Exists(project.State("journal.jsonl")));
    }

    [Theory]
    [InlineData("scene set cript door model 1", "There's no scene cript. The project has crypt and props/torch.")]
    [InlineData("scene set ../scenes/crypt door model 1", "There's no scene ../scenes/crypt. The project has crypt and props/torch.")]
    [InlineData("scene set crypt door/handel model 1", "crypt has no entity door/handel. Under door it has handle and leaf.")]
    [InlineData("scene set crypt floor/crack model 1", "crypt has no entity floor/crack. Under floor it has nothing.")]
    [InlineData("scene set props/torch wick model 1", "props/torch has no entity wick. At its top it has bracket and flame.")]
    [InlineData("scene set crypt torch-left/flame model 1", "crypt has no entity torch-left/flame. torch-left places the scene props/torch, so what's under it is in that scene. Name it there: props/torch flame.")]
    [InlineData("scene set crypt door opens-with lever", "lever isn't one JSON value. Text goes in double quotes, such as \"lever\", and three numbers are written [1, 0, 2].")]
    [InlineData("scene set crypt door transform.position [1, 0, 2] 3", "[1, 0, 2] 3 isn't one JSON value. Text goes in double quotes, such as \"lever\", and three numbers are written [1, 0, 2].")]
    [InlineData("scene set crypt door opens-with 1 // for now", "1 // for now isn't one JSON value. Text goes in double quotes, such as \"lever\", and three numbers are written [1, 0, 2].")]
    [InlineData("scene set crypt door opens-with \"\\ud800\"", "\"\\ud800\" isn't one JSON value. Text goes in double quotes, such as \"lever\", and three numbers are written [1, 0, 2].")]
    [InlineData("scene set crypt door children {}", "children isn't a component: it's where a scene file keeps the entities under another. Name one of those by its path, such as door/handle.")]
    [InlineData("scene set crypt door children.handle {}", "children isn't a component: it's where a scene file keeps the entities under another. Name one of those by its path, such as door/handle.")]
    [InlineData("scene unset crypt torch-left scene", "scene isn't a component: it's how a scene file says which scene is placed there. Name a component, such as transform.")]
    [InlineData("scene set crypt door transform..x 1", "transform..x doesn't name a value. A component's name comes first and a dot goes before each name in it, such as transform.position.")]
    [InlineData("scene set crypt floor model.file 1", "entities.floor.model in content/scenes/crypt.json isn't an object, so there's no file in it. Set it as a whole.")]
    [InlineData("scene unset crypt door/handle transform.rotation", "crypt: door/handle transform.rotation isn't set, so there's nothing to remove.")]
    public void Refuses_with_why_and_what_would_work_and_changes_nothing(string command, string why)
    {
        using var project = CommandProject.Sample();
        var before = project.Files();

        Assert.Equal(why, project.Commands().Refuses(command));

        Assert.Equal(before, project.Files());
        Assert.False(File.Exists(project.State("journal.jsonl")));
    }

    [Fact]
    public void Refuses_a_file_that_is_not_json_and_says_which_line_is_wrong()
    {
        using var project = new TempProject();
        string file = project.Write("yard", "{\n  \"entities\": {\n    \"gate\": {{ },\n  },\n}\n");
        string before = File.ReadAllText(file);

        string why = project.Commands().Refuses("scene set yard gate open true");

        Assert.StartsWith("content/scenes/yard.json can't be read, so it has to be fixed by hand first. Line 3 ", why);
        Assert.Equal(before, File.ReadAllText(file));
    }

    [Fact]
    public void Replaces_a_text_with_a_broken_escape_in_it()
    {
        using var project = new TempProject();
        project.Write("yard", """{ "entities": { "gate": { "sign": "\ud800" } } }""");

        project.Commands().Does("scene set yard gate sign \"\\u0041\"");

        Assert.Equal("""{ "entities": { "gate": { "sign": "\u0041" } } }""", File.ReadAllText(project.FileOf("yard")));
    }

    [Fact]
    public void Refuses_an_entity_that_is_in_the_file_twice()
    {
        using var project = new TempProject();
        project.Write("yard", """{ "entities": { "gate": { "open": true }, "gate": {} } }""");

        Assert.Equal(
            "entities.gate in content/scenes/yard.json is there twice, so it isn't clear which is meant. Take one of them out by hand first.",
            project.Commands().Refuses("scene set yard gate open false"));
    }

    [Fact]
    public void Puts_a_new_value_of_a_transform_in_its_place_and_a_new_component_before_the_children()
    {
        using var project = new TempProject();
        project.Write("yard", """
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
            """);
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
            """, File.ReadAllText(project.FileOf("yard")));
    }

    [Fact]
    public void Undoing_a_value_whose_component_was_new_takes_the_component_away_again()
    {
        using var project = CommandProject.Sample();
        var before = project.Files();
        var commands = project.Commands();

        commands.Does("scene set crypt rules transform.position [1, 0, 2]");
        Assert.True(project.Open().Scene!.Find("rules")!.Has(SceneTransform.Component));
        commands.Does("undo");

        Assert.Equal(before, project.Files());
    }

    [Fact]
    public void Undo_puts_every_byte_back_after_any_component_of_the_sample_is_removed()
    {
        using var project = CommandProject.Sample();
        var before = project.Files();
        var commands = project.Commands();
        foreach (string scene in new[] { "crypt", "props/torch" })
        {
            var open = SceneSession.Start(project.FileOf(scene));
            foreach (var row in open.Rows)
            {
                foreach (string component in open.Scene!.Find(row.Path)!.Components.Keys)
                {
                    commands.Does($"scene unset {scene} {row.Path} {component}");
                    commands.Does("undo");
                    Assert.True(before[$"content/scenes/{scene}.json"] == project.Files()[$"content/scenes/{scene}.json"], $"{scene} {row.Path} {component}");
                }
            }
        }
    }

    [Fact]
    public void Names_with_spaces_are_written_in_quotes()
    {
        using var project = new TempProject();
        project.Write("back yard", """{ "entities": { "big gate": { "children": { "bell": {} } } } }""");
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

        var arguments = new CommandArguments(new UndoCommand(), $"{written} and more");
        Assert.Equal(name, arguments.Next());
        Assert.Equal("and more", arguments.Rest());
    }

    [Fact]
    public void Asks_for_one_change_and_leaves_the_rest_to_what_records_it()
    {
        using var project = CommandProject.Sample();
        var values = new NotedValues("""{ "entities": { "door": { "transform": {} } } }""");
        var command = new SceneSetCommand();
        var scenes = new SceneFolder(project.Scenes);

        command.Run(new CommandCall(
            new CommandArguments(command, "crypt door transform.scale 3"), scenes, ProjectFolder.Of(scenes), values, new CommandHistory([], "daniel", values)));

        Assert.Equal("set content/scenes/crypt.json entities.door.transform.scale 3 [position, rotation, scale]", Assert.Single(values.Asked));
    }

    /// <summary>Stands in for the files: gives values out of one text and only notes what it's asked to change.</summary>
    private sealed class NotedValues(string text) : IProjectValues
    {
        public List<string> Asked { get; } = [];

        public string? Get(string file, IReadOnlyList<string> path) => JsonText.Get(text, path);

        public string? Text(string file) => text;

        public void SetText(string file, string? now) => Asked.Add($"file {file} {now}");

        public bool Set(string file, IReadOnlyList<string> path, string json, IReadOnlyList<string>? order = null, JsonNotes? notes = null)
        {
            Asked.Add($"set {file} {string.Join('.', path)} {json} [{string.Join(", ", order ?? [])}]");
            return true;
        }

        public bool Remove(string file, IReadOnlyList<string> path, bool above = false)
        {
            Asked.Add($"remove {file} {string.Join('.', path)}");
            return true;
        }

        public void Rename(string file, IReadOnlyList<string> path, string key) =>
            Asked.Add($"rename {file} {string.Join('.', path)} {key}");

        public JsonNotes Notes(string file, IReadOnlyList<string> path) => JsonNotes.None;

        public void TakeOut(ValueChange added) => Asked.Add($"take out {added.File} {string.Join('.', added.Path)}");

        public void PutBack(ValueChange removed) => Asked.Add($"put back {removed.File} {string.Join('.', removed.Path)}");
    }
}
