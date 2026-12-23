using System.Numerics;
using SuperEditor.Commands;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// Moves the selected entity by its handle. While an arrow is held, the session shows the entity where the mouse has
/// it and no file is touched, and letting go sends one command. <see cref="SceneControls"/> tells it where the mouse
/// is, as a point on <see cref="Screen"/>, and the game in the view reads from <see cref="Look"/> what to draw.
/// </summary>
/// <param name="commands">What moves the entity in its file. Without one there's no handle.</param>
public sealed class MoveDrag(SceneSession session, ICommandRunner? commands)
{
    /// <summary>How far apart the places are that a drag stops at while it goes in steps, in the numbers of the file.</summary>
    public const float Step = 0.25f;

    /// <summary>How many digits after the point a position is written with, so a file doesn't fill with long tails.</summary>
    private const int Digits = 3;

    private Hold? _hold;
    private MoveAxis? _over;

    /// <summary>The size of the scene view's picture in interface units, which the handle is sized against.</summary>
    public Vector2 Screen { get; set; }

    /// <summary>Whether an arrow is held.</summary>
    public bool Holds => _hold is not null;

    /// <summary>How the handle shows, or null when nothing can be moved.</summary>
    public HandleLook? Look => commands is null ? null : new HandleLook(Screen.Y, _hold?.Axis ?? _over);

    private HandlePlace? Place => commands is null ? null : MoveHandle.Of(session.Scene, session.Placed, session.Selected);

    /// <summary>Lights the arrow under the mouse, or none for a mouse that isn't over the view or is doing something else.</summary>
    public void Hover(Vector2? at) =>
        _over = at is { } point && Place is { } place ? MoveHandle.At(session.Camera.Current, Screen, place, point) : null;

    /// <summary>Takes hold of the arrow at a point, and says whether there was one.</summary>
    public bool Take(Vector2 at)
    {
        var camera = session.Camera.Current;
        if (Place is not { } place
            || MoveHandle.At(camera, Screen, place, at) is not { } axis
            || MoveHandle.Along(place.Origin, MoveHandle.Direction(place.Parent, axis), camera.Ray(at, Screen)) is not { } along)
        {
            return false;
        }

        _hold = new Hold(session.Name!, session.Selected!, axis, along, at);
        return true;
    }

    /// <summary>
    /// Shows the entity where the point of the arrow that was taken hold of is under the mouse again, or a whole number
    /// of steps from where it was with <paramref name="stepped"/>. Where the mouse says nothing useful, such as over
    /// the horizon the arrow points at, the entity stays where it was last. It's false once there's nothing to move:
    /// the entity is gone, or something else was selected.
    /// </summary>
    public bool To(Vector2 at, bool stepped)
    {
        if (_hold is not { } hold || hold.Scene != session.Name || hold.Path != session.Selected || Place is not { } place)
        {
            GiveUp();
            return false;
        }

        // A mouse that is back where it went down leaves the entity exactly where its file has it.
        if (at == hold.From)
        {
            session.StopTrying();
            return true;
        }

        // Counted from the file and not from the last tick, so nothing adds up over a long drag.
        var start = SceneTransform.Values(session.Scene!.Find(hold.Path)!)!.Value.Position;
        var origin = Vector3.Transform(start, place.Parent);
        var direction = MoveHandle.Direction(place.Parent, hold.Axis);
        if (MoveHandle.Along(origin, direction, session.Camera.Current.Ray(at, Screen)) is not { } along
            || MoveHandle.CountedFrom(place.Parent, origin + direction * (along - hold.Along)) is not { } counted)
        {
            return true;
        }

        // Only the arrow's own number is taken, as the other two come back a little off from the way there and back.
        // It's the only one that's rounded too: the other two stay what the file has, however many digits that is.
        int axis = (int)hold.Axis;
        float by = counted[axis] - start[axis];
        float moved = Rounded(start[axis] + (stepped ? MathF.Round(by / Step) * Step : by));
        if (moved == Rounded(start[axis]))
        {
            session.StopTrying();
        }
        else
        {
            var position = start;
            position[axis] = moved;
            session.Try(hold.Path, position);
        }

        return true;
    }

    /// <summary>
    /// Lets go of the arrow, with one command that puts the entity where it shows, and says whether it sent one: an
    /// entity that is where it was needs none. What shows afterwards is what the file has.
    /// </summary>
    public bool Drop()
    {
        _hold = null;
        if (commands is null || session.Tried is not { } tried)
        {
            return false;
        }

        string value = $"{SceneTransform.Component}.{SceneTransform.Position}";
        commands.Run(SceneValue.SetCommand(session.Name!, tried.Path, value, SceneTransform.Json(tried.Position)));
        session.StopTrying();
        return true;
    }

    /// <summary>Lets go of the arrow with the entity back where it was and nothing sent.</summary>
    public void GiveUp()
    {
        if (_hold is not null)
        {
            _hold = null;
            session.StopTrying();
        }
    }

    private static float Rounded(float number) => (float)Math.Round(number, Digits);

    /// <summary>What was taken hold of: an arrow of an entity, how far along it, and where the mouse was.</summary>
    private sealed record Hold(string Scene, string Path, MoveAxis Axis, float Along, Vector2 From);
}
