using System.Numerics;
using Super;

namespace SuperEditor.SceneView;

/// <summary>
/// The game inside a <see cref="ModelPreview"/>: one model in the scene view's light, turning on the spot in front of a
/// camera that stays where it is.
/// </summary>
public sealed class ModelPreviewGame(World world, Content content, ModelPreview preview) : IGame
{
    private const float SecondsPerTurn = 8f;

    private (Entity Entity, ModelRef Ref, ModelPreviewData Model)? _shown;

    /// <summary>How long the model has been turning.</summary>
    private float _seconds;

    /// <summary>The model the picture is of, for a test to look at.</summary>
    public string? Shown => _shown?.Model.Name;

    /// <summary>Where that stands, for a test to look at.</summary>
    public Transform Place => world.Get<Transform>(_shown!.Value.Entity);

    public void Load()
    {
        world.Spawn(SceneViewGame.Sky);
        world.Spawn(SceneViewGame.Sun);

        // Every model is made as big as this ball, so the camera never has to move.
        var camera = new SceneCamera { Yaw = 0f, Pitch = 0.35f };
        camera.Frame(Vector3.Zero, 1f);
        world.Spawn(camera.Current);
    }

    public void Update(GameTime time)
    {
        preview.Update();
        if (_shown is { } shown)
        {
            _seconds += time.TickSeconds;
            world.Get<Transform>(shown.Entity) = Turned(shown.Model, _seconds);
        }
    }

    /// <summary>Shows a model in place of the last one, which is let go of.</summary>
    internal void Show(ModelPreviewData model)
    {
        if (_shown is { } last)
        {
            world.Destroy(last.Entity);
            content.Models.Unload(last.Ref);
        }

        _seconds = 0f;
        var named = content.Model(model.Name);
        _shown = (world.Spawn(Turned(model, 0f), new Model(named)), named, model);
    }

    /// <summary>
    /// Where a model stands after this many seconds: turned about the up axis through its middle, which is at the origin,
    /// and reaching one unit from there. It starts a little from the side, where most things show best.
    /// </summary>
    public static Transform Turned(ModelPreviewData model, float seconds)
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (0.1f + seconds / SecondsPerTurn) * MathF.Tau);
        return new Transform(Vector3.Transform(-model.Center, turn) / model.Radius, turn, new Vector3(1f / model.Radius));
    }
}
