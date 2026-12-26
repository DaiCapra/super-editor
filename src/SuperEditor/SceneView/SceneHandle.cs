using System.Numerics;
using Super;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>Where a handle stands: on an entity, along the axes the entity's own numbers are counted in.</summary>
/// <param name="Origin">The entity's place in the world, where the handle's middle is.</param>
/// <param name="Parent">What the entity's transform is counted from, as a place in the world: its parent, or the world itself.</param>
/// <param name="Rotation">How far the entity is turned round x, y and z, in the degrees of its file.</param>
public readonly record struct HandlePlace(Vector3 Origin, Matrix4x4 Parent, Vector3 Rotation = default)
{
    /// <summary>The way in the world from one whole number of the position to the next along an axis.</summary>
    public Vector3 Unit(int axis) => Parent.GetRow(axis).AsVector3();

    /// <summary>The way in the world that one of the entity's own axes points, which its scale is counted along.</summary>
    public Vector3 Own(int axis) => InWorld(axis, Rotation);

    /// <summary>
    /// The way in the world that an axis points for something with this parent that's turned by these degrees. It's as
    /// long as the parent makes it.
    /// </summary>
    public Vector3 InWorld(int axis, Vector3 degrees) =>
        Vector3.TransformNormal(Vector3.Transform(Vector3.Zero.WithElement(axis, 1f), SceneTransform.Turned(degrees)), Parent);
}

/// <summary>What of the handle isn't in the scene: how big it is, which part is lit and what it does.</summary>
/// <param name="ScreenHeight">How tall the scene view's picture is in interface units, which the handle is sized against.</param>
/// <param name="Lit">The part under the mouse or being dragged, or null when there's none.</param>
/// <param name="Tool">Which of the handles it is.</param>
/// <param name="Rotation">How far the entity it's on is turned, as <see cref="HandlePlace"/> has it.</param>
public readonly record struct HandleLook(float ScreenHeight, int? Lit, HandleTool Tool = HandleTool.Move, Vector3 Rotation = default);

/// <summary>
/// The three handles as one, for whoever only knows which is picked. A part of a handle is a number: the axis that an
/// arrow, a ring or a box is for, which is 0 for x, 1 for y and 2 for z, or <see cref="ScaleHandle.All"/>.
/// </summary>
public static class SceneHandle
{
    /// <summary>How far a lit part's colour goes towards white.</summary>
    private const float Lightened = 0.6f;

    /// <summary>The part nearest to a point on a screen of this size, or null when the point is on none of them.</summary>
    public static int? At(HandleTool tool, in Camera camera, Vector2 screen, in HandlePlace place, Vector2 point) => tool switch
    {
        HandleTool.Rotate => RotateHandle.At(camera, screen, place, point),
        HandleTool.Scale => ScaleHandle.At(camera, screen, place, point),
        _ => MoveHandle.At(camera, screen, place, point),
    };

    /// <summary>Draws the handle that <paramref name="look"/> is of.</summary>
    public static void Draw(DebugCanvas debug, in Camera camera, in HandlePlace place, HandleLook look)
    {
        switch (look.Tool)
        {
            case HandleTool.Rotate:
                RotateHandle.Draw(debug, camera, place, look);
                break;
            case HandleTool.Scale:
                ScaleHandle.Draw(debug, camera, place, look);
                break;
            default:
                MoveHandle.Draw(debug, camera, place, look);
                break;
        }
    }

    /// <summary>The colour of an axis' part, which is lighter when it's lit.</summary>
    internal static Color ColorOf(int axis, bool lit) => lit ? AxisColors.Of(axis).Mix(Color.White, Lightened) : AxisColors.Of(axis);

    /// <summary>The three axes with the lit one last, so that what's drawn for it is over the others where they meet.</summary>
    internal static IEnumerable<int> LitLast(int? lit) => Enumerable.Range(0, 3).OrderBy(axis => axis == lit);

    /// <summary>How far a point is from the nearest place on the line between two others.</summary>
    internal static float Distance(Vector2 point, Vector2 from, Vector2 to)
    {
        var line = to - from;
        float length = line.LengthSquared();
        float share = length > 0f ? Math.Clamp(Vector2.Dot(point - from, line) / length, 0f, 1f) : 0f;
        return Vector2.Distance(point, from + line * share);
    }
}
