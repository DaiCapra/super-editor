using System.Numerics;
using Super;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// One of the entities that a handle changes, as its files have it. Each method gives the numbers its file would have
/// after a change in the world, so entities under different parents can do the same thing. A number that needn't change
/// stays as it is, however many digits it has.
/// </summary>
/// <param name="Path">Its path in the open scene.</param>
/// <param name="Values">Its transform, counted from its parent.</param>
/// <param name="Parent">Its parent as a place in the world, which can be turned back into nothing.</param>
public sealed record HandledEntity(string Path, TransformValues Values, Matrix4x4 Parent)
{
    /// <summary>
    /// The least that a drag makes of a scale, whichever way that points. An entity with none would be gone from the view,
    /// and one past none would be inside out.
    /// </summary>
    public const float LeastScale = 0.01f;

    /// <summary>The key of the entity it counts its place from, where that can become another one, as in a running game.</summary>
    public string? Under { get; init; }

    private readonly Matrix4x4 _toParent = Matrix4x4.Invert(Parent, out var inverse) ? inverse : Matrix4x4.Identity;

    /// <summary>Its place in the world.</summary>
    public Vector3 Place => Vector3.Transform(Values.Position, Parent);

    /// <summary>
    /// The entities at these paths that can be changed: those that have a transform, which can be the one of the
    /// entity whose place they took, and whose parent isn't squashed flat. One inside a placed scene is changed in that place only.
    /// </summary>
    public static IReadOnlyList<HandledEntity> Of(WholeScene? whole, IReadOnlyList<PlacedEntity> placed, IReadOnlyList<string> paths)
    {
        var found = new List<HandledEntity>(paths.Count);
        if (whole is null)
        {
            return found;
        }

        // Looked up by name, as a whole level can be selected.
        var places = placed.ToDictionary(one => one.Key, StringComparer.Ordinal);
        foreach (string path in paths)
        {
            if (whole.Scene.Find(path) is { } entity && SceneTransform.Values(entity) is { } values
                && places.TryGetValue(path, out var place))
            {
                var parent = place.Parent is { } above ? places[above].World : Matrix4x4.Identity;
                if (Matrix4x4.Invert(parent, out _))
                {
                    found.Add(new HandledEntity(path, values, parent));
                }
            }
        }

        return found;
    }

    /// <summary>Moved by this much in the world.</summary>
    public TransformValues Moved(Vector3 by)
    {
        var way = Vector3.TransformNormal(by, _toParent);
        var position = Values.Position;
        for (int axis = 0; axis < 3; axis++)
        {
            float unit = Parent.GetRow(axis).AsVector3().Length();
            float moved = SnapGrid.Rounded(position[axis] + way[axis], unit);
            if (MathF.Abs(way[axis]) * MathF.Max(unit, 1f) >= SnapGrid.Smallest / 2f)
            {
                position[axis] = moved;
            }
        }

        return Values with { Position = position };
    }

    /// <summary>
    /// Turned by some degrees round an axis through a point of the world, which it goes round as well. The axis is one unit
    /// long.
    /// </summary>
    public TransformValues Turned(Vector3 point, Vector3 axis, float degrees)
    {
        var from = Place - point;
        var to = Vector3.Transform(from, Quaternion.CreateFromAxisAngle(axis, float.DegreesToRadians(degrees)));

        // The axis as its parent has it, from two directions across it, so it also holds under a parent that's a mirror.
        var first = Vector3.Normalize(Vector3.Cross(axis, MathF.Abs(axis.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));
        var second = Vector3.Cross(axis, first);
        var own = Vector3.Normalize(Vector3.Cross(Vector3.TransformNormal(first, _toParent), Vector3.TransformNormal(second, _toParent)));
        return Moved(to - from) with { Rotation = SceneAngles.Turned(Values.Rotation, own, degrees) };
    }

    /// <summary>
    /// Made some times as big along one of its own axes, or along all of them for <see cref="ScaleHandle.All"/>, where it
    /// stands. It never gets smaller than <see cref="LeastScale"/>, and one that has less or none already doesn't shrink.
    /// </summary>
    public TransformValues Scaled(int part, float times)
    {
        var scale = Values.Scale;
        for (int axis = 0; axis < 3; axis++)
        {
            if (part == axis || part == ScaleHandle.All)
            {
                float size = MathF.Abs(scale[axis]);
                scale[axis] = SnapGrid.RoundedScale(MathF.CopySign(MathF.Max(size * times, MathF.Min(size, LeastScale)), scale[axis]));
            }
        }

        return Values with { Scale = scale };
    }
}
