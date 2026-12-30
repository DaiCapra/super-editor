using System.Numerics;
using SuperEditor.Commands;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// Moves, turns and scales the selected entities by the handle on the one that was picked last. While a part of it is
/// held, the entities show as the mouse has them and nothing is changed, and letting go makes that one change, in the file or in the
/// running game as the <see cref="SceneSources"/> say.
/// <see cref="SceneControls"/> tells it where the mouse is, as a point on <see cref="Screen"/>, and the game in the view
/// reads from <see cref="Look"/> what to draw. A point on a component's shape is taken hold of and let go in the same way,
/// which <see cref="Shapes"/> does.
/// </summary>
/// <param name="drawing">What says which handle it is.</param>
/// <param name="records">What has the schema that says which of a game's own components have a shape. Without one, none has.</param>
public sealed class MoveDrag(SceneSources sources, SceneSession session, ICommandRunner commands, SceneDrawing drawing, RecordFolder? records = null)
{
    private readonly DragPath _path = new();
    private HandleHold? _hold;
    private int? _over;

    /// <summary>The size of the scene view's picture in interface units, which the handle is sized against.</summary>
    public Vector2 Screen { get; set; }

    /// <summary>The shapes of what's selected, and the drag of a point on one.</summary>
    public ShapeDrag Shapes { get; } = new(sources, session, commands, records);

    /// <summary>Whether a part of the handle is held, or a point of a shape.</summary>
    public bool Holds => _hold is not null || Shapes.Holds;

    /// <summary>What the numbers that are dragged go in steps as. A shape's size does as a position does.</summary>
    internal HandleTool Steps => Shapes.Holds ? HandleTool.Move : Tool;

    /// <summary>Which handle it is. One that's held stays what it was, whatever is picked meanwhile.</summary>
    public HandleTool Tool => _hold?.Tool ?? drawing.Tool;

    /// <summary>Whether what's dragged is to fly off when it's let go, where it can.</summary>
    public bool Flings { get; set; }

    /// <summary>How what's dragged would fly off if it was let go of now, or null when it would stay where it is.</summary>
    private Fling? Fling => Flings && _hold is { } hold && sources.Live is { CanFling: true } && _path.Last is var (from, to, seconds)
        ? hold.Speed(Screen, from, to, seconds) : null;

    /// <summary>How the handle shows, on an entity that can be changed.</summary>
    public HandleLook Look => new(Screen.Y, _hold?.Part ?? _over, Tool, Rotation, Fling);

    /// <summary>How far the entity with the handle is turned, as it shows.</summary>
    private Vector3 Rotation => sources.Now is { Selected: { } key } now && now.ValuesOf(key) is { } values ? values.Rotation : Vector3.Zero;

    /// <summary>
    /// Lights the part of the handle under the mouse, or none for a mouse that isn't over the view or is doing something
    /// else.
    /// </summary>
    public void Hover(Vector2? at) =>
        _over = !Shapes.Hover(sources.Now.Placed, Screen, at) && at is { } point && sources.Now.HandleIn(sources.Now.Placed) is { } place
            ? SceneHandle.At(Tool, session.Camera.Current, Screen, place with { Rotation = Rotation }, point)
            : null;

    /// <summary>
    /// Takes hold of the part of the handle at a point, if there is one. A shape's point goes first where the two meet, as
    /// it's the smaller.
    /// </summary>
    public void Take(Vector2 at)
    {
        _hold = Shapes.Take(sources.Now.Placed, Screen, at) ? null : HandleHold.Take(sources.Now, session.Camera, Tool, Screen, at);
        _path.Start(at);
    }

    /// <summary>Notes where the mouse is this much later, for how fast the drag goes.</summary>
    public void Follow(Vector2 at, float seconds) => _path.Add(at, seconds);

    /// <summary>
    /// Shows the entities as a drag to this point has them, in their own numbers: freely, or a whole number of
    /// steps from what they were with <paramref name="step"/>. Where the mouse says nothing useful, such as over the
    /// horizon an arrow points at, they stay as they were last. It's false once there's nothing to drag: the entity is
    /// gone, or something else was selected.
    /// </summary>
    public bool To(Vector2 at, float? step = null)
    {
        if (Shapes.Holds)
        {
            return Shapes.To(sources.Now.Placed, Screen, at, step);
        }

        if (_hold is not { } hold || !hold.Holds(sources.Now))
        {
            GiveUp();
            return false;
        }

        // A mouse that is back where it went down leaves everything exactly as the files have it.
        if (at == hold.From)
        {
            hold.GiveUp();
        }
        else if (hold.To(Screen, at, step) is { } transforms)
        {
            // With none of them changed this shows everything where it was.
            sources.Now.Try(transforms, hold.Entities);
        }

        return true;
    }

    /// <summary>
    /// Lets go of the handle, which makes the entities what they show as, and says whether that was any change: ones that are
    /// as they were need none. With <see cref="Flings"/>, what's still moving flies off in the running game instead.
    /// </summary>
    public bool Drop()
    {
        if (Shapes.Holds)
        {
            return Shapes.Drop();
        }

        var fling = Fling;
        _hold = null;
        if (fling is { } flies)
        {
            sources.Live!.Fling(flies);
            return true;
        }

        return sources.Now.Drop();
    }

    /// <summary>Lets go of the handle with everything back as it was and nothing sent.</summary>
    public void GiveUp()
    {
        Shapes.GiveUp();
        if (_hold is { } hold)
        {
            _hold = null;
            hold.GiveUp();
        }
    }
}
