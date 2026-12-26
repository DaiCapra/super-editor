using System.Numerics;
using Rendition;
using Super;
using SuperEditor.Play;
using SuperEditor.Scenes;
using SuperEditor.SceneView;
using static SuperEditor.Tests.SceneView.CookedBuild;

namespace SuperEditor.Tests.SceneView;

/// <summary>Which models the scene view has, as they're read from the game's build beside it.</summary>
public sealed class SceneModelsTests : IDisposable
{
    private const string Yard = """
        {
          "entities": {
            "log": { "model": "log.glb", "transform": { "position": [1, 0, 0] } },
            "other-log": { "model": "log.glb" },
            "stone": { "model": "stone.glb" },
            "ball": { "model": "sphere" },
          },
        }
        """;

    private static readonly ModelData Log = Block(new Vector3(0f, 0f, 0f), new Vector3(4f, 2f, 1f));
    private static readonly ModelData Stone = Block(new Vector3(-1f, 0f, -1f), new Vector3(1f, 1f, 1f));

    private readonly TempProject _project = TempProject.Yard(Yard);
    private readonly SceneSession _session;
    private readonly SceneModels _models;

    public SceneModelsTests()
    {
        AddGame(_project);
        _session = _project.Open();
        _models = new SceneModels(_session, GamePlay.For(_project.Root));
    }

    public void Dispose() => _project.Dispose();

    private Vector3 MiddleOf(string key) => ScenePlacement.Find(_session.Placed, key)!.Box!.Value.Translation;

    /// <summary>Has the build looked at again and everything read that it changed.</summary>
    private void PlayUntilLookedAtAgain()
    {
        for (int i = 0; i < SceneModels.LookEvery; i++)
        {
            _models.Update(wait: true);
        }
    }

    /// <summary>Plays without waiting for what's read until something is so.</summary>
    private void Until(Func<bool> so)
    {
        for (int i = 0; i < 5000 && !so(); i++)
        {
            _models.Update();
            Thread.Sleep(1);
        }

        Assert.True(so());
    }

    [Fact]
    public void Has_the_models_the_scene_names_and_tells_the_session_how_big_they_are()
    {
        Write(_project, ("log.glb", Log), ("stone.glb", Stone), ("unused.glb", Stone));
        Vectors.AssertNear(new Vector3(1f, 0.5f, 0f), MiddleOf("log"));

        _models.Update(wait: true);

        Assert.True(_models.Rests);
        Assert.Equal(new ModelBox(Vector3.Zero, new Vector3(4f, 2f, 1f)), _models.Of("log.glb")!.Box);
        Assert.NotNull(_models.Of("stone.glb"));
        Assert.Null(_models.Of("unused.glb"));
        Assert.Null(_models.Of("sphere"));
        Vectors.AssertNear(new Vector3(3f, 1f, 0.5f), MiddleOf("log"));
        Vectors.AssertNear(new Vector3(2f, 1f, 0.5f), MiddleOf("other-log"));
        Vectors.AssertNear(Vector3.Zero, MiddleOf("ball"));

        // Nothing more happens while neither the scene nor the build changes.
        int revision = _models.Revision;
        var placed = _session.Placed;
        PlayUntilLookedAtAgain();
        Assert.Equal(revision, _models.Revision);
        Assert.Same(placed, _session.Placed);
    }

    [Fact]
    public void Reads_beside_the_interface_and_takes_what_arrives_a_few_at_a_time()
    {
        // Each is as much as goes to the GPU in one tick, so they show one tick after the other.
        Write(_project, ("log.glb", Block(Vector3.Zero, Vector3.One, Picture(1500, 1))), ("stone.glb", Block(Vector3.Zero, Vector3.One, Picture(1500, 2))));

        _models.Update();
        Assert.False(_models.Rests);

        // Long enough for both to have been read by the next tick, so that it's the tick that holds one back.
        Thread.Sleep(500);
        int arrived = 0;
        bool HasAnother()
        {
            int now = new[] { "log.glb", "stone.glb" }.Count(name => _models.Of(name) is not null);
            Assert.InRange(now, arrived, arrived + 1);
            arrived = now;
            return now == 2;
        }

        Until(HasAnother);
        Until(() => _models.Rests);
        Assert.Equal(2, _models.Revision);
    }

    [Fact]
    public void Keeps_the_box_for_a_model_that_is_not_in_the_build_or_is_broken()
    {
        Write(_project, ("log.glb", null));

        _models.Update(wait: true);

        Assert.True(_models.Rests);
        Assert.Null(_models.Of("log.glb"));
        Assert.Null(_models.Of("stone.glb"));
        Vectors.AssertNear(new Vector3(1f, 0.5f, 0f), MiddleOf("log"));
    }

    [Fact]
    public void Keeps_the_box_for_a_model_with_nothing_to_see()
    {
        Write(_project, ("log.glb", Block(Vector3.One, Vector3.One)), ("stone.glb", Block(Vector3.Zero, new Vector3(float.NaN))));

        _models.Update(wait: true);

        Assert.Null(_models.Of("log.glb"));
        Assert.Null(_models.Of("stone.glb"));
    }

    [Fact]
    public void Takes_what_another_build_changed_and_keeps_the_rest()
    {
        _models.Update(wait: true);
        Assert.True(_models.Rests);

        Write(_project, ("log.glb", Log), ("stone.glb", Stone));
        PlayUntilLookedAtAgain();
        var (log, stone) = (_models.Of("log.glb"), _models.Of("stone.glb"));
        Assert.NotNull(log);
        Assert.NotNull(stone);

        Write(_project, ("log.glb", Stone), ("stone.glb", Stone));
        PlayUntilLookedAtAgain();
        Assert.Equal(stone.Box, _models.Of("log.glb")!.Box);
        Assert.Same(stone, _models.Of("stone.glb"));

        Write(_project, ("stone.glb", Stone));
        PlayUntilLookedAtAgain();
        Assert.Null(_models.Of("log.glb"));
        Vectors.AssertNear(new Vector3(1f, 0.5f, 0f), MiddleOf("log"));
        Assert.Same(stone, _models.Of("stone.glb"));
    }

    [Fact]
    public void Keeps_what_it_has_while_a_build_is_writing_its_files()
    {
        Write(_project, ("log.glb", Log), ("stone.glb", Stone));
        _models.Update(wait: true);
        var log = _models.Of("log.glb");

        File.Delete(Path.Combine(Content(_project), ContentManifest.FileName));
        PlayUntilLookedAtAgain();

        Assert.NotNull(log);
        Assert.Same(log, _models.Of("log.glb"));
    }

    [Fact]
    public void Tries_a_model_again_whose_file_could_not_be_read()
    {
        Write(_project, ("log.glb", Log), ("stone.glb", Stone));
        string file = Path.Combine(Content(_project), ContentManifest.ObjectPath(new CookedFolder(Content(_project)).HashOf("log.glb")));
        File.Move(file, file + ".away");
        _models.Update(wait: true);
        Assert.Null(_models.Of("log.glb"));
        Assert.True(_models.Rests);

        File.Move(file + ".away", file);
        PlayUntilLookedAtAgain();

        Assert.NotNull(_models.Of("log.glb"));
    }

    [Fact]
    public void Follows_the_scene_when_it_names_other_models()
    {
        Write(_project, ("log.glb", Log), ("stone.glb", Stone));
        _project.Write("yard", """{ "entities": { "log": { "model": "log.glb" } } }""");
        _session.Reload();
        _models.Update(wait: true);
        Assert.NotNull(_models.Of("log.glb"));
        Assert.Null(_models.Of("stone.glb"));

        _project.Write("yard", """{ "entities": { "rock": { "model": "stone.glb" } } }""");
        _session.Reload();
        _models.Update(wait: true);

        Assert.Null(_models.Of("log.glb"));
        Assert.NotNull(_models.Of("stone.glb"));
        Vectors.AssertNear(new Vector3(0f, 0.5f, 0f), MiddleOf("rock"));
    }

    [Fact]
    public void Keeps_trying_a_position_when_a_model_arrives_in_the_middle_of_a_drag()
    {
        Write(_project, ("log.glb", Log));
        Assert.True(_session.Try("log", new Vector3(10f, 0f, 0f)));

        _models.Update(wait: true);

        Vectors.AssertNear(new Vector3(12f, 1f, 0.5f), MiddleOf("log"));
        _session.StopTrying();
        Vectors.AssertNear(new Vector3(3f, 1f, 0.5f), MiddleOf("log"));
    }

    [Fact]
    public void Frames_a_scene_that_was_just_opened_by_its_models_and_never_moves_a_camera_someone_has_moved()
    {
        Write(_project, ("log.glb", Block(Vector3.Zero, new Vector3(100f, 10f, 10f))));
        float byBoxes = _session.Camera.Distance;

        _models.Update(wait: true);
        Assert.True(_session.Camera.Distance > byBoxes * 5f, "The camera should stand back to see all of a log this long.");

        // Another build is no reason to look elsewhere.
        float byModels = _session.Camera.Distance;
        Write(_project, ("log.glb", Log));
        PlayUntilLookedAtAgain();
        Assert.Equal(byModels, _session.Camera.Distance);

        _session.Open("yard");
        _session.Camera.Zoom(1f);
        float zoomed = _session.Camera.Distance;
        Write(_project, ("log.glb", Block(Vector3.Zero, new Vector3(200f, 10f, 10f))));
        PlayUntilLookedAtAgain();
        Assert.Equal(zoomed, _session.Camera.Distance);
    }

    [Fact]
    public void Shows_only_shapes_without_a_game()
    {
        var models = new SceneModels(_session, null);

        models.Update(wait: true);

        Assert.True(models.Rests);
        Assert.Null(models.Of("log.glb"));
        Vectors.AssertNear(new Vector3(1f, 0.5f, 0f), MiddleOf("log"));
    }

    [Fact]
    public void Leaves_the_games_own_shaders_out_and_puts_what_the_model_shared_in_it()
    {
        Write(_project, shares: true, ("log.glb", Block(Vector3.Zero, Vector3.One, Picture(4, 9), shader: "slime")));

        _models.Update(wait: true);

        var model = _models.Of("log.glb")!;
        var read = ModelFile.Read(new MemoryStream(model.Bytes), "log.glb");
        Assert.All(read.MaterialShaders, Assert.Null);
        Assert.Equal(9, Assert.Single(read.Textures).Mips[0][0]);
        Assert.Empty(model.Shared.Pictures);
        Assert.Empty(model.Shared.Triangles);
    }

    [Fact]
    public void Gives_the_picture_what_a_model_shares_and_grey_for_what_is_no_longer_there()
    {
        Write(_project, shares: true, ("log.glb", Block(Vector3.Zero, Vector3.One, Picture(4, 9))));
        _models.Update(wait: true);
        var files = new SceneModelFiles();
        Assert.Null(files.KindOf("log.glb"));

        files.Put(_models.Of("log.glb")!);

        Assert.Equal(ContentKind.Model, files.KindOf("log.glb"));
        Assert.Equal(9, Shade());

        // The triangles are kept, so only the colours go when a build takes both files away.
        Directory.Delete(Path.Combine(Content(_project), "objects"), recursive: true);
        Assert.Equal(128, Shade());

        int Shade()
        {
            using var stream = ((IContentFiles)files).Open("log.glb");
            var model = ModelFile.Read(
                stream,
                "log.glb",
                hash =>
                {
                    using var picture = files.OpenObject(hash);
                    return TextureData.Read(picture, hash);
                },
                files.OpenObject);
            Assert.Equal(3, model.Vertices.Length);
            return Assert.Single(model.Textures).Mips[0][0];
        }
    }
}
