using System.Numerics;
using SuperEditor.Commands;
using SuperEditor.Hierarchy;
using SuperEditor.Scenes;

namespace SuperEditor.Tests;

public sealed class SceneSessionTests : IDisposable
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

    private const string Torch = """{ "entities": { "bracket": {}, "flame": { "transform": { "position": [0, 0.5, 0] }, "model": "models/flame.glb" } } }""";

    private readonly TempProject _project = TempProject.With(("crypt", Crypt), ("props/torch", Torch));
    private readonly SceneSession _session;

    public SceneSessionTests() => _session = _project.Open();

    public void Dispose() => _project.Dispose();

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
        Assert.Equal("crypt", _session.Name);
        Assert.Equal(["crypt", "props/torch"], _session.Names);
        Assert.Empty(_session.Problems);
        Assert.Equal(6, _session.Scene!.All.Count);
        Assert.Contains(_session.Placed, placed => placed is { Key: "torch-left//flame", Owner: "torch-left" });
        Assert.Null(_session.Selected);
    }

    [Fact]
    public void Opens_a_scene_at_the_top_of_the_folder_before_one_further_in()
    {
        using var project = TempProject.With(("props/torch", Torch), ("yard", "{}"));

        Assert.Equal("yard", project.Open().Name);

        File.Delete(project.FileOf("yard"));
        Assert.Equal("props/torch", project.Open().Name);
    }

    [Fact]
    public void Opens_the_scene_file_it_is_started_with()
    {
        var session = SceneSession.Start(_project.FileOf("props/torch"));

        Assert.Equal("props/torch", session.Name);
        Assert.Equal(["bracket", "flame"], session.Rows.Select(row => row.Path));
    }

    [Fact]
    public void Says_so_when_the_scene_it_is_started_with_is_not_there()
    {
        var session = SceneSession.Start(_project.FileOf("cellar"));

        Assert.Equal("cellar", session.Name);
        Assert.Null(session.Scene);
        Assert.Contains("cellar.scene: there's no such file", Assert.Single(session.Problems));

        // It's read as soon as it's there.
        _project.Write("cellar", """{ "entities": { "barrel": {} } }""");
        Assert.True(session.Refresh());
        Assert.NotNull(session.Scene!.Find("barrel"));
        Assert.Empty(session.Problems);
    }

    [Fact]
    public void Reads_the_scene_again_when_its_file_changes_and_only_then()
    {
        int revision = _session.Revision;

        Assert.False(_session.Refresh());
        Assert.Equal(revision, _session.Revision);

        _project.Write("crypt", Crypt.Replace("\"floor\"", "\"ground\""));

        Assert.True(_session.Refresh());
        Assert.True(_session.Revision > revision);
        Assert.Null(_session.Scene!.Find("floor"));
        Assert.NotNull(_session.Scene.Find("ground"));
        Assert.Contains(_session.Rows, row => row.Path == "ground");
        Assert.False(_session.Refresh());
    }

    [Fact]
    public void Reads_the_scene_again_when_a_scene_placed_in_it_changes()
    {
        _project.Write("props/torch", Torch.Replace("0.5", "0.75"));

        Assert.True(_session.Refresh());
        var flame = Assert.Single(_session.Placed, placed => placed.Key == "torch-left//flame");
        Assert.Equal(new Vector3(-2f, 1.75f, 0f), flame.World.Translation);
    }

    [Fact]
    public void Shows_an_entity_that_takes_the_place_of_the_one_at_the_top_of_its_scene_as_the_game_has_it()
    {
        using var project = TempProject.YardWithLamp("""
            {
              "entities": {
                "near": { "scene": "props/lamp" },
                "far": { "scene": "props/lamp", "transform": { "position": [9, 0, 0] }, "flame/transform": { "position": [0, 5, 0] } },
              },
            }
            """);
        var session = project.Open("near");
        Vector3 At(string key) => Assert.Single(session.Placed, placed => placed.Key == key).World.Translation;

        Assert.Equal(["near", "near//flame", "far", "far//flame"], session.Placed.Select(placed => placed.Key));
        Assert.Equal(["models/lamp.glb", null, "models/lamp.glb", null], session.Placed.Select(placed => placed.Model));
        Assert.Equal((new Vector3(0f, 2f, 0f), new Vector3(0f, 3f, 0f)), (At("near"), At("near//flame")));
        Assert.Equal((new Vector3(9f, 0f, 0f), new Vector3(9f, 5f, 0f)), (At("far"), At("far//flame")));

        // The hierarchy starts with the file's own entities, each closed over what its scene brings.
        Assert.Equal(["far", "near"], session.Rows.Select(row => row.Path));
        Assert.All(session.Rows, row => Assert.True(row is { Kind: EntityKind.Scene, Note: "props/lamp", HasChildren: true, Open: false, Placed: false }));

        // One with no transform of its own is tried at another place with all it has from its scene.
        Assert.True(session.Try("near", new Vector3(1f, 1f, 1f)));
        Assert.Equal((new Vector3(1f, 1f, 1f), new Vector3(1f, 2f, 1f)), (At("near"), At("near//flame")));
        session.StopTrying();
        Assert.Equal(new Vector3(0f, 2f, 0f), At("near"));
    }

    [Fact]
    public void Knows_a_placed_scene_by_the_case_its_name_is_written_in()
    {
        _project.Write("crypt", Crypt.Replace("props/torch", "props/Torch"));
        Assert.True(_session.Refresh());

        string problem = Assert.Single(_session.Problems);
        Assert.Equal("crypt.scene:11: \"torch-left\" places props/Torch, which isn't among the scenes, as a name's case counts.", problem);
        Assert.Contains(_session.Placed, placed => placed is { Key: "torch-left", Look: PlacedLook.Missing });
    }

    [Fact]
    public void Keeps_the_last_scene_that_could_be_read_while_the_file_is_broken_and_lists_what_is_wrong()
    {
        _session.Select("floor");

        _project.Write("crypt", "{\n  \"entities\": {\n    \"door\": {\n");

        Assert.True(_session.Refresh());
        Assert.NotNull(_session.Scene!.Find("floor"));
        Assert.Equal("floor", _session.Selected);
        Assert.StartsWith("crypt.scene:4: ", Assert.Single(_session.Problems));

        _project.Write("crypt", Crypt);
        Assert.True(_session.Refresh());
        Assert.Empty(_session.Problems);
    }

    [Fact]
    public void Lists_what_is_wrong_in_a_scene_that_can_still_be_read()
    {
        _project.Write("crypt", """
            {
              "entities": {
                "ghost": { "scene": "props/ghost" },
                "mirror": { "scene": "crypt" },
                "door": {}, "door": {},
              },
            }
            """);

        var session = _project.Open();

        Assert.Equal(
            [
                "crypt.scene:3: \"ghost\" places props/ghost, which isn't among the scenes.",
                "crypt.scene:4: \"mirror\" places crypt, which is the scene it's in, so it would never end.",
                "crypt.scene:5: Two entities here are named \"door\". Only the first is read.",
            ],
            session.Problems);
    }

    [Fact]
    public void Lets_go_of_the_selection_when_its_entity_is_gone_from_the_file()
    {
        _session.Select("door/handle");

        _project.Write("crypt", Crypt.Replace("\"handle\"", "\"knob\""));
        _session.Refresh();

        Assert.Null(_session.Selected);
    }

    [Fact]
    public void Selects_only_what_the_scene_has()
    {
        _session.Select("door/leaf");
        Assert.Equal("door/leaf", _session.Selected);

        _session.Select("door/window");
        Assert.Null(_session.Selected);

        _session.Select("floor");
        _session.Select(null);
        Assert.Null(_session.Selected);
    }

    [Fact]
    public void Shows_and_hides_an_entitys_children_and_opens_the_way_to_one_that_is_revealed()
    {
        Assert.Equal(["door", "door/handle", "door/leaf", "door/leaf/knocker", "floor", "torch-left"], _session.Rows.Select(row => row.Path));

        _session.Toggle("door/leaf");
        _session.Toggle("door");
        Assert.Equal(["door", "floor", "torch-left"], _session.Rows.Select(row => row.Path));
        Assert.True(_session.IsCollapsed("door"));

        // Selecting in the hierarchy itself opens nothing, as the row is in sight to be clicked.
        _session.Select("floor");
        Assert.Null(_session.Revealed);

        int reveals = _session.Reveals;
        _session.Select("door/leaf/knocker", reveal: true);
        Assert.Equal("door/leaf/knocker", _session.Revealed);
        Assert.Equal(reveals + 1, _session.Reveals);
        Assert.Contains(_session.Rows, row => row.Path == "door/leaf/knocker");

        _session.Toggle("door");
        Assert.DoesNotContain(_session.Rows, row => row.Path == "door/handle");
    }

    [Fact]
    public void Steps_through_the_rows_as_the_arrow_keys_do_in_a_tree()
    {
        var rows = new HierarchyTree(_session);
        rows.Step(1);
        Assert.Equal("door", _session.Selected);
        rows.Step(1);
        Assert.Equal("door/handle", _session.Selected);
        rows.Step(-5);
        Assert.Equal("door", _session.Selected);

        // Left closes an open entity, and from a closed one goes to its parent. Right does the opposite.
        rows.Close();
        Assert.Equal("door", _session.Selected);
        Assert.True(_session.IsCollapsed("door"));
        rows.Step(1);
        Assert.Equal("floor", _session.Selected);

        _session.Select("door");
        rows.Open();
        Assert.False(_session.IsCollapsed("door"));
        Assert.Equal("door", _session.Selected);
        rows.Open();
        Assert.Equal("door/handle", _session.Selected);
        rows.Close();
        Assert.Equal("door", _session.Selected);

        _session.Select(null);
        rows.Step(-1);
        Assert.Equal("torch-left", _session.Selected);
    }

    [Fact]
    public void Opens_another_scene_of_the_folder_with_nothing_selected()
    {
        _session.Select("floor");
        _session.Toggle("door");

        _session.Open("props/torch");

        Assert.Equal("props/torch", _session.Name);
        Assert.Null(_session.Selected);
        Assert.Equal(["bracket", "flame"], _session.Rows.Select(row => row.Path));

        // The first is as it was left.
        _session.Open("crypt");
        Assert.True(_session.IsCollapsed("door"));
        Assert.Equal("floor", _session.Selected);
    }

    [Fact]
    public void Reveals_an_entity_of_the_scene_in_a_file_and_opens_that_scene_first()
    {
        _session.Toggle("door");

        Assert.True(_session.RevealFile("content/scenes/crypt.scene", "door/handle"));
        Assert.Equal(("crypt", "door/handle", "door/handle"), (_session.Name, _session.Selected, _session.Revealed));
        Assert.False(_session.IsCollapsed("door"));

        Assert.True(_session.RevealFile("content/scenes/props/torch.scene", "flame"));
        Assert.Equal(("props/torch", "flame", "flame"), (_session.Name, _session.Selected, _session.Revealed));

        Assert.True(_session.RevealFile("content/scenes/crypt.scene", null));
        Assert.Equal(("crypt", null), (_session.Name, _session.Selected));
    }

    [Theory]
    [InlineData("content/items/axe.json")]
    [InlineData("content/scenes/cellar.scene")]
    [InlineData("../elsewhere/crypt.scene")]
    public void Reveals_nothing_in_a_file_that_is_no_scene_of_the_project(string file)
    {
        _session.Select("floor");

        Assert.False(_session.RevealFile(file, "door"));
        Assert.Equal(("crypt", "floor"), (_session.Name, _session.Selected));
        Assert.False(SceneSession.Start(null).RevealFile(file, "door"));
    }

    [Fact]
    public void Sees_scenes_that_are_added_to_the_folder()
    {
        var names = _session.Names;

        _session.RefreshNames();
        Assert.Same(names, _session.Names);

        _project.Write("cellar", "{}");
        _session.RefreshNames();
        Assert.Equal(["cellar", "crypt", "props/torch"], _session.Names);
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
        // Opening a scene looks at all of it: from the torch at -2 to the door at 4.
        Assert.InRange(_session.Camera.Pivot.X, -1.5f, 0f);
        float whole = _session.Camera.Distance;

        _session.Select("door");
        _session.FrameSelection();
        Assert.Equal(4f, _session.Camera.Pivot.Z, 3);
        Assert.True(_session.Camera.Distance < whole, "One door should be framed from nearer than the whole crypt.");

        _session.Select("torch-left");
        _session.FrameSelection();
        Assert.Equal(new Vector3(-2f, 2f, 0f), _session.Camera.Pivot);
    }

    [Theory]
    [InlineData("door", "gate")]
    [InlineData("door/leaf", "gate/leaf")]
    [InlineData("floor", "floor")]
    public void Keeps_the_selection_and_the_folding_of_an_entity_that_a_command_renames(string selected, string expected)
    {
        var commands = new EditorCommands(_session);
        _session.Toggle("door/leaf");
        _session.Select(selected);

        Assert.True(commands.Run("scene rename crypt door gate").Ok);
        Assert.Equal(expected, _session.Selected);
        Assert.True(_session.IsCollapsed("gate/leaf"));

        Assert.True(commands.Run("undo").Ok);
        Assert.Equal(selected, _session.Selected);
        Assert.True(_session.IsCollapsed("door/leaf"));
        Assert.False(_session.IsCollapsed("gate/leaf"));
    }

    [Fact]
    public void Leaves_the_selection_alone_when_an_entity_of_another_scene_is_renamed()
    {
        _project.Write("hall", Crypt);
        _session.Select("door");

        Assert.True(new EditorCommands(_session).Run("scene rename hall door gate").Ok);

        Assert.Equal("door", _session.Selected);
    }

    [Fact]
    public void The_hierarchy_lists_what_is_inside_a_placed_scene_as_rows_that_can_be_selected_too()
    {
        using var project = TempProject.YardWithLamp("""
            { "entities": { "far": { "scene": "props/lamp", "children": { "shade": {} } }, "near": { "scene": "props/lamp" }, "zone": {} } }
            """);
        var session = project.Open("far");
        Assert.Equal(["far", "near", "zone"], session.Rows.Select(row => row.Path));

        session.Toggle("far");

        Assert.Equal(["far", "far//flame", "far/shade", "near", "zone"], session.Rows.Select(row => row.Path));
        Assert.Equal([false, true, false, false, false], session.Rows.Select(row => row.Placed));
        Assert.False(session.IsCollapsed("far"));
        Assert.True(session.IsCollapsed("near"));

        // The arrow keys go through what's inside a placed scene too.
        var rows = new HierarchyTree(session);
        session.Select("far");
        rows.Step(1);
        Assert.Equal("far//flame", session.Selected);
        rows.Step(1);
        Assert.Equal("far/shade", session.Selected);

        // It can also be named as its path is written.
        session.Select("near/flame");
        Assert.Equal("near//flame", session.Selected);
        session.Select("near/smoke");
        Assert.Null(session.Selected);

        // The right arrow opens a placed scene, and then goes to the first row under it.
        session.Select("near");
        rows.Open();
        Assert.False(session.IsCollapsed("near"));
        Assert.Equal("near", session.Selected);
        session.Select("far");
        rows.Open();
        Assert.Equal("far//flame", session.Selected);

        session.Toggle("far");
        Assert.Equal(["far", "near", "near//flame", "zone"], session.Rows.Select(row => row.Path));

        // Revealing an entity under one that places a scene opens it.
        session.Select("far/shade", reveal: true);
        Assert.Contains("far/shade", session.Rows.Select(row => row.Path));
    }
}
