using System.Numerics;
using SuperEditor.Commands;

namespace SuperEditor.Tests;

public class SceneSessionTests
{
    private const string Crypt = """
        {
          "entities": {
            "door": {
              "transform": { "position": [0, 0, 4] },
              "children": {
                "leaf": { "model": "models/door.glb", "children": { "knocker": { "model": "models/knocker.glb" } } },
                "handle": { "model": "models/handle.glb" },
              },
            },
            "floor": { "transform": {}, "model": "models/floor.glb" },
            "torch-left": { "scene": "props/torch", "transform": { "position": [-2, 1, 0] } },
          },
        }
        """;

    private const string Torch = """{ "entities": { "flame": { "transform": { "position": [0, 0.5, 0] }, "model": "models/flame.glb" } } }""";

    private static TempProject Project() => TempProject.With(("crypt", Crypt), ("props/torch", Torch));

    [Fact]
    public void Has_no_scene_when_it_is_started_with_nothing()
    {
        var session = SceneSession.Start(null);

        Assert.Null(session.Name);
        Assert.Null(session.Scene);
        Assert.Empty(session.Rows);
        Assert.Empty(session.Placed);
        Assert.Empty(session.Names);
        Assert.False(session.Refresh());
    }

    [Fact]
    public void Opens_a_projects_first_scene_with_the_scenes_it_places_laid_out()
    {
        using var project = Project();

        var session = project.Open();

        Assert.Equal("crypt", session.Name);
        Assert.Equal(["crypt", "props/torch"], session.Names);
        Assert.Empty(session.Problems);
        Assert.Equal(6, session.Scene!.Count);
        Assert.Contains(session.Placed, placed => placed is { Key: "torch-left//flame", Owner: "torch-left" });
        Assert.Null(session.Selected);
    }

    [Fact]
    public void Opens_a_scene_at_the_top_of_the_folder_before_one_further_in()
    {
        using var project = new TempProject();
        project.Write("props/torch", Torch);
        project.Write("yard", "{}");

        Assert.Equal("yard", project.Open().Name);

        File.Delete(project.FileOf("yard"));
        Assert.Equal("props/torch", project.Open().Name);
    }

    [Fact]
    public void Opens_the_scene_file_it_is_started_with()
    {
        using var project = Project();

        var session = SceneSession.Start(project.FileOf("props/torch"));

        Assert.Equal("props/torch", session.Name);
        Assert.Equal(["flame"], session.Rows.Select(row => row.Path));
    }

    [Fact]
    public void Says_so_when_the_scene_it_is_started_with_is_not_there()
    {
        using var project = Project();

        var session = SceneSession.Start(project.FileOf("cellar"));

        Assert.Equal("cellar", session.Name);
        Assert.Null(session.Scene);
        Assert.Contains("cellar.json: there's no such file", Assert.Single(session.Problems));

        // It's read as soon as it's there.
        project.Write("cellar", """{ "entities": { "barrel": {} } }""");
        Assert.True(session.Refresh());
        Assert.NotNull(session.Scene!.Find("barrel"));
        Assert.Empty(session.Problems);
    }

    [Fact]
    public void Reads_the_scene_again_when_its_file_changes_and_only_then()
    {
        using var project = Project();
        var session = project.Open();
        int revision = session.Revision;

        Assert.False(session.Refresh());
        Assert.Equal(revision, session.Revision);

        project.Write("crypt", Crypt.Replace("\"floor\"", "\"ground\""));

        Assert.True(session.Refresh());
        Assert.True(session.Revision > revision);
        Assert.Null(session.Scene!.Find("floor"));
        Assert.NotNull(session.Scene.Find("ground"));
        Assert.Contains(session.Rows, row => row.Path == "ground");
        Assert.False(session.Refresh());
    }

    [Fact]
    public void Reads_the_scene_again_when_a_scene_placed_in_it_changes()
    {
        using var project = Project();
        var session = project.Open();

        project.Write("props/torch", Torch.Replace("0.5", "0.75"));

        Assert.True(session.Refresh());
        var flame = Assert.Single(session.Placed, placed => placed.Key == "torch-left//flame");
        Assert.Equal(new Vector3(-2f, 1.75f, 0f), flame.World.Translation);
    }

    [Fact]
    public void Keeps_the_last_scene_that_could_be_read_while_the_file_is_broken_and_lists_what_is_wrong()
    {
        using var project = Project();
        var session = project.Open();
        session.Select("floor");

        project.Write("crypt", "{\n  \"entities\": {\n    \"door\": {\n");

        Assert.True(session.Refresh());
        Assert.NotNull(session.Scene!.Find("floor"));
        Assert.Equal("floor", session.Selected);
        Assert.StartsWith("crypt.json:4: ", Assert.Single(session.Problems));

        project.Write("crypt", Crypt);
        Assert.True(session.Refresh());
        Assert.Empty(session.Problems);
    }

    [Fact]
    public void Lists_what_is_wrong_in_a_scene_that_can_still_be_read()
    {
        using var project = Project();
        project.Write("crypt", """
            {
              "entities": {
                "ghost": { "scene": "props/ghost" },
                "mirror": { "scene": "crypt" },
                "door": {}, "door": {},
              },
            }
            """);

        var session = project.Open();

        Assert.Equal(
            [
                "crypt.json:3: \"ghost\" places props/ghost, which isn't among the scenes.",
                "crypt.json:4: \"mirror\" places crypt, which is the scene it's in, so it would never end.",
                "crypt.json:5: Two entities here are named \"door\". Only the first is read.",
            ],
            session.Problems);
    }

    [Fact]
    public void Lets_go_of_the_selection_when_its_entity_is_gone_from_the_file()
    {
        using var project = Project();
        var session = project.Open();
        session.Select("door/handle");

        project.Write("crypt", Crypt.Replace("\"handle\"", "\"knob\""));
        session.Refresh();

        Assert.Null(session.Selected);
    }

    [Fact]
    public void Selects_only_what_the_scene_has()
    {
        using var project = Project();
        var session = project.Open();

        session.Select("door/leaf");
        Assert.Equal("door/leaf", session.Selected);

        session.Select("door/window");
        Assert.Null(session.Selected);

        session.Select("floor");
        session.Select(null);
        Assert.Null(session.Selected);
    }

    [Fact]
    public void Shows_and_hides_an_entitys_children_and_opens_the_way_to_one_that_is_revealed()
    {
        using var project = Project();
        var session = project.Open();
        Assert.Equal(["door", "door/handle", "door/leaf", "door/leaf/knocker", "floor", "torch-left"], session.Rows.Select(row => row.Path));

        session.Toggle("door/leaf");
        session.Toggle("door");
        Assert.Equal(["door", "floor", "torch-left"], session.Rows.Select(row => row.Path));
        Assert.True(session.IsCollapsed("door"));

        // Selecting in the hierarchy itself opens nothing, as the row is in sight to be clicked.
        session.Select("floor");
        Assert.Null(session.Revealed);

        int reveals = session.Reveals;
        session.Select("door/leaf/knocker", reveal: true);
        Assert.Equal("door/leaf/knocker", session.Revealed);
        Assert.Equal(reveals + 1, session.Reveals);
        Assert.Contains(session.Rows, row => row.Path == "door/leaf/knocker");

        session.Toggle("door");
        Assert.DoesNotContain(session.Rows, row => row.Path == "door/handle");
    }

    [Fact]
    public void Steps_through_the_rows_as_the_arrow_keys_do_in_a_tree()
    {
        using var project = Project();
        var session = project.Open();

        session.SelectRow(1);
        Assert.Equal("door", session.Selected);
        session.SelectRow(1);
        Assert.Equal("door/handle", session.Selected);
        session.SelectRow(-5);
        Assert.Equal("door", session.Selected);

        // Left closes an open entity, and from a closed one goes to its parent. Right does the opposite.
        session.CloseSelected();
        Assert.Equal("door", session.Selected);
        Assert.True(session.IsCollapsed("door"));
        session.SelectRow(1);
        Assert.Equal("floor", session.Selected);

        session.Select("door");
        session.OpenSelected();
        Assert.False(session.IsCollapsed("door"));
        Assert.Equal("door", session.Selected);
        session.OpenSelected();
        Assert.Equal("door/handle", session.Selected);
        session.CloseSelected();
        Assert.Equal("door", session.Selected);

        session.Select(null);
        session.SelectRow(-1);
        Assert.Equal("torch-left", session.Selected);
    }

    [Fact]
    public void Opens_another_scene_of_the_folder_with_nothing_selected()
    {
        using var project = Project();
        var session = project.Open();
        session.Select("floor");
        session.Toggle("door");

        session.Open("props/torch");

        Assert.Equal("props/torch", session.Name);
        Assert.Null(session.Selected);
        Assert.Equal(["flame"], session.Rows.Select(row => row.Path));

        session.Open("crypt");
        Assert.False(session.IsCollapsed("door"));
    }

    [Fact]
    public void Sees_scenes_that_are_added_to_the_folder()
    {
        using var project = Project();
        var session = project.Open();
        var names = session.Names;

        session.RefreshNames();
        Assert.Same(names, session.Names);

        project.Write("cellar", "{}");
        session.RefreshNames();
        Assert.Equal(["cellar", "crypt", "props/torch"], session.Names);
    }

    [Fact]
    public void Opens_the_first_scene_added_to_a_project_that_had_none()
    {
        using var project = new TempProject();
        var session = project.Open();
        Assert.Null(session.Name);
        Assert.NotNull(session.Folder);

        project.Write("yard", """{ "entities": { "crate": {} } }""");
        session.RefreshNames();

        Assert.Equal("yard", session.Name);
        Assert.NotNull(session.Scene!.Find("crate"));

        // One that's open stays open when more are added.
        project.Write("alley", "{}");
        session.RefreshNames();
        Assert.Equal("yard", session.Name);
    }

    [Fact]
    public void Frames_the_selection_and_everything_under_it_or_the_whole_scene_with_none()
    {
        using var project = Project();
        var session = project.Open();

        // Opening a scene looks at all of it: from the torch at -2 to the door at 4.
        Assert.InRange(session.Camera.Pivot.X, -1.5f, 0f);
        float whole = session.Camera.Distance;

        session.Select("door");
        session.FrameSelection();
        Assert.Equal(4f, session.Camera.Pivot.Z, 3);
        Assert.True(session.Camera.Distance < whole, "One door should be framed from nearer than the whole crypt.");

        session.Select("torch-left");
        session.FrameSelection();
        Assert.Equal(new Vector3(-2f, 2f, 0f), session.Camera.Pivot);
    }

    [Theory]
    [InlineData("door", "gate")]
    [InlineData("door/leaf", "gate/leaf")]
    [InlineData("floor", "floor")]
    public void Keeps_the_selection_and_the_folding_of_an_entity_that_a_command_renames(string selected, string expected)
    {
        using var project = Project();
        var session = project.Open();
        var commands = EditorCommands.For(session);
        session.Toggle("door/leaf");
        session.Select(selected);

        Assert.True(commands.Run("scene rename crypt door gate").Ok);
        Assert.Equal(expected, session.Selected);
        Assert.True(session.IsCollapsed("gate/leaf"));

        Assert.True(commands.Run("undo").Ok);
        Assert.Equal(selected, session.Selected);
        Assert.True(session.IsCollapsed("door/leaf"));
        Assert.False(session.IsCollapsed("gate/leaf"));
    }

    [Fact]
    public void Leaves_the_selection_alone_when_an_entity_of_another_scene_is_renamed()
    {
        using var project = TempProject.With(("crypt", Crypt), ("hall", Crypt), ("props/torch", Torch));
        var session = project.Open();
        session.Select("door");

        Assert.True(EditorCommands.For(session).Run("scene rename hall door gate").Ok);

        Assert.Equal("door", session.Selected);
    }
}
