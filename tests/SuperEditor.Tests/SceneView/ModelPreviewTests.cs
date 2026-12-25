using System.Numerics;
using Super;
using SuperEditor.SceneView;

namespace SuperEditor.Tests.SceneView;

/// <summary>
/// The model that turns over the names to pick from. Without a window there's no picture, but the game inside the preview
/// plays, and it's hidden whenever the picture needn't be drawn.
/// </summary>
public class ModelPreviewTests
{
    private const string Axe = "models/axe.glb";
    private const string Bread = "models/bread.glb";
    private const string CryptKey = "models/crypt-key.glb";
    private const string Torch = "models/torch.glb";

    /// <summary>The list, open on a project whose game was built with some of its models, once the field's own shows.</summary>
    private static ModelPreviewHost Open(params string[] built)
    {
        var host = ModelPreviewHost.Start([Axe, .. built]);
        host.Click("pick:model");
        host.Until(() => host.Picture is { Hidden: false });
        return host;
    }

    [Fact]
    public void Shows_what_the_field_has_when_the_list_opens_and_turns_it()
    {
        using var host = ModelPreviewHost.Start([Axe]);
        Assert.Null(host.Picture);

        host.Click("pick:model");
        host.Until(() => host.Picture is { Hidden: false });
        var game = host.Picture!.Game;
        Assert.Equal(Axe, game.Shown);

        var before = game.Place;
        host.Run.Ticks(30);
        Assert.False(host.Picture.Hidden);
        Assert.Equal(before.Scale, game.Place.Scale);

        // Half a second of a turn that takes eight.
        var turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 30f * host.Run.Time.TickSeconds / 8f * MathF.Tau) * before.Rotation;
        Assert.Equal(1f, MathF.Abs(Quaternion.Dot(turned, game.Place.Rotation)), 4);
    }

    [Fact]
    public void Follows_the_mouse_and_the_arrows_and_what_is_typed()
    {
        using var host = Open(Bread, CryptKey, Torch);
        void Shows(string model) => host.Until(() => host.Picture!.Game.Shown == model);

        host.Run.MoveTo(host.Run.FrameOf("name:" + CryptKey).Middle);
        Shows(CryptKey);

        host.Run.MoveTo(Vector2.Zero);
        host.Press(Key.Down);
        Shows(Axe);
        host.Press(Key.Down);
        Shows(Bread);

        host.Click("name-search");
        host.Type("torch");
        Shows(Torch);
    }

    [Fact]
    public void Rests_once_the_list_closes_however_that_happens()
    {
        using var host = Open();
        host.Close();
        host.AssertRests();

        host.Click("pick:model");
        host.Until(() => host.Picture is { Hidden: false });
        host.Click("name:" + Axe);
        host.AssertRests();

        host.Click("pick:model");
        host.Until(() => host.Picture is { Hidden: false });
        host.Game.Shows = false;
        host.AssertRests();
    }

    [Fact]
    public void Says_why_a_model_can_not_be_shown_and_draws_nothing_for_it()
    {
        using var host = ModelPreviewHost.Start(["models/broken.glb"]);
        host.Project.WriteFile("content/models/broken.glb", "");
        host.Click("pick:model");
        host.Until(() => host.Shows("The game's last build doesn't have this model. Play the game to see it here."));

        host.Type("broken");
        host.Until(() => host.Shows("models/broken.glb is not a current model file. Cook it again."));
        Assert.True(host.Picture!.Hidden);
    }

    [Fact]
    public void Finds_a_model_the_game_was_built_with_since_the_list_was_last_open()
    {
        using var host = ModelPreviewHost.Start([]);
        host.Click("pick:model");
        host.Until(() => host.Shows("The game's last build doesn't have this model. Play the game to see it here."));
        host.Close();
        host.AssertRests();

        ModelPreviewHost.Build(host.Project, Axe);
        host.Click("pick:model");

        host.Until(() => host.Picture is { Hidden: false });
    }

    [Fact]
    public void Says_that_there_is_no_game_to_take_a_model_from()
    {
        using var host = ModelPreviewHost.Start([], hasGame: false);

        host.Click("pick:model");

        Assert.Contains(host.Run.ShownText, text => text.Text.StartsWith("There's no game to play"));
        Assert.Null(host.Picture);
    }

    [Theory]
    [InlineData(0.05f)]
    [InlineData(400f)]
    public void Fits_a_model_of_any_size_in_the_picture_whichever_way_it_is_turned(float size)
    {
        var model = new ModelPreviewData("rod", [], new Vector3(3f, 2f, 1f) * size, size);
        var camera = new SceneCamera { Yaw = 0f, Pitch = 0.35f };
        camera.Frame(Vector3.Zero, 1f);
        var picture = new Vector2(ModelPreview.Width, ModelPreview.Height);

        for (float seconds = 0f; seconds < 8f; seconds += 0.5f)
        {
            var place = ModelPreviewGame.Turned(model, seconds).Matrix;
            Assert.True(Vector3.Transform(model.Center, place).Length() < 1e-4f);
            foreach (var way in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitX, -Vector3.UnitY, -Vector3.UnitZ })
            {
                var shown = camera.Current.Pixel(Vector3.Transform(model.Center + way * size, place), picture)!.Value;
                Assert.InRange(shown.X, 0f, picture.X);
                Assert.InRange(shown.Y, 0f, picture.Y);
            }
        }
    }
}
