using System.Numerics;
using System.Text.Json;
using SuperEditor.Scenes;
using SuperEditor.SceneView;

namespace SuperEditor.Commands;

/// <summary>Puts a camera of a scene somewhere in the world and has it look at a point, for <c>scene aim</c>.</summary>
internal static class SceneAim
{
    /// <summary>How little of a direction may go sideways for it to be straight up or down, where any way round is as good.</summary>
    private const float Sideways = 1e-4f;

    /// <summary>
    /// Moves and turns the camera's entity, so that its handle and what's under it go along. An entity with no transform
    /// stays without one, and the camera's own two points are written in place of that.
    /// </summary>
    public static CommandResult Run(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string path = call.Arguments.Next();
        string from = call.Arguments.Next();
        string to = call.Arguments.Next();
        call.Arguments.End();
        tree.At(path);
        var (eye, target) = ViewCommands.Sight(from, to);
        string name = $"{tree.Name}: {path}";
        var placed = tree.Whole() is { } whole ? ScenePlacement.Of(whole) : [];
        if (ScenePlacement.Find(placed, path) is not { } entity
            || !entity.Components.TryGetValue(SceneCameraComponent.Name, out var camera) || camera.ValueKind == JsonValueKind.Null)
        {
            throw new CommandRefused($"{name} has no camera to aim. {SceneValue.Command(tree.Name, path, SceneCameraComponent.Name, SceneCameraComponent.Start)} gives it one.");
        }

        var parent = entity.Parent is { } above ? ScenePlacement.Find(placed, above)!.World : Matrix4x4.Identity;
        if (!Matrix4x4.Invert(parent, out var toParent))
        {
            throw new CommandRefused($"{name} is under something that's scaled to nothing, so it can't be put anywhere.");
        }

        (eye, target) = (Vector3.Transform(eye, toParent), Vector3.Transform(target, toParent));
        var values = SceneTransform.Values(entity.Components) is { } transform
            ? Turned(name, transform, camera, eye, target, parent)
            : [Point(SceneCameraComponent.Position, eye, parent), Point(SceneCameraComponent.Target, target, parent)];
        bool changed = false;
        foreach (var (value, json) in values)
        {
            changed |= SceneValue.Of(call.Values, tree, path, value).Set(json);
        }

        return new CommandResult(true, changed ? $"{name} looks from {from} at {to}." : $"{name} looks that way already.");
    }

    /// <summary>What changes of an entity with this transform to have its camera there. All points are counted from its parent.</summary>
    private static IReadOnlyList<(string Value, string Json)> Turned(
        string name, TransformValues transform, JsonElement camera, Vector3 eye, Vector3 target, in Matrix4x4 parent)
    {
        var position = SceneTransform.Vector(camera, SceneCameraComponent.Position) ?? Vector3.Zero;
        var way = (SceneTransform.Vector(camera, SceneCameraComponent.Target) ?? position) - position;
        var values = new List<(string, string)>();
        if (way == Vector3.Zero)
        {
            // It looks at the point it's at, so there's no way to turn. It gets one, as far as what it's to look at.
            way = SceneCameraComponent.Ahead * MathF.Max(SnapGrid.Rounded(Vector3.Distance(eye, target)), 1f);
            values.Add(($"{SceneCameraComponent.Name}.{SceneCameraComponent.Target}", SceneTransform.Json(position + way)));
        }

        var own = way * transform.Scale;
        if (own == Vector3.Zero)
        {
            throw new CommandRefused($"{name} is scaled to nothing the way its camera looks, so it can't be aimed. Give its transform another scale.");
        }

        // What turns the way it looks now into straight ahead, and that into where it has to look. A camera is always
        // level, so only the way counts, and turning by two angles never tips the entity over.
        var turn = Quaternion.Concatenate(Quaternion.Conjugate(SceneTransform.Turned(Angles(own))), SceneTransform.Turned(Angles(target - eye)));
        var rotation = Vector3.Normalize(own) == SceneCameraComponent.Ahead
            ? Tidy(Angles(target - eye))
            : SceneAngles.Of(turn, transform.Rotation);
        var at = eye - Vector3.Transform(position * transform.Scale, SceneTransform.Turned(rotation));
        if (rotation != transform.Rotation)
        {
            values.Add(($"{SceneTransform.Component}.{SceneTransform.Rotation}", SceneTransform.Json(rotation)));
        }

        var written = Rounded(at, parent);
        if (written != transform.Position)
        {
            values.Insert(0, ($"{SceneTransform.Component}.{SceneTransform.Position}", SceneTransform.Json(written)));
        }

        return values;
    }

    /// <summary>The turns round x and y in degrees that make what looks straight ahead look this way.</summary>
    private static Vector3 Angles(Vector3 way)
    {
        way = Vector3.Normalize(way);
        float round = MathF.Abs(way.X) < Sideways && MathF.Abs(way.Z) < Sideways ? 0f : MathF.Atan2(-way.X, -way.Z);
        return new Vector3(float.RadiansToDegrees(MathF.Asin(Math.Clamp(way.Y, -1f, 1f))), float.RadiansToDegrees(round), 0f);
    }

    private static Vector3 Tidy(Vector3 degrees) => new(SceneAngles.Tidy(degrees.X), SceneAngles.Tidy(degrees.Y), SceneAngles.Tidy(degrees.Z));

    private static (string Value, string Json) Point(string field, Vector3 point, in Matrix4x4 parent) =>
        ($"{SceneCameraComponent.Name}.{field}", SceneTransform.Json(Rounded(point, parent)));

    /// <summary>A point as a position is written, under a parent that stands like this.</summary>
    private static Vector3 Rounded(Vector3 point, in Matrix4x4 parent)
    {
        for (int axis = 0; axis < 3; axis++)
        {
            point[axis] = SnapGrid.Rounded(point[axis], parent.GetRow(axis).AsVector3().Length());
        }

        return point;
    }
}
