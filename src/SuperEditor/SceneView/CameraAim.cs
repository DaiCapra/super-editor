using System.Numerics;
using System.Text.Json;
using Super;
using SuperEditor.Commands;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// Where the cameras of a scene look. Each has a small pyramid that opens the way it looks, and a selected one shows all it
/// sees up to its target, as its <see cref="FrustumShape"/>. A camera can also be given the view that the scene view has.
/// </summary>
public static class CameraAim
{
    /// <summary>How far from a camera its pyramid reaches, in units of the world.</summary>
    private const float Reach = 0.8f;

    /// <summary>The least that the point to look at is away, so that where it's written says well enough which way that is.</summary>
    private const float Nearest = 1f;

    private static readonly DebugLook Line = new(Thickness: 1.2f);

    /// <summary>
    /// The command that has the selected entity's camera see what the scene view does, as Unity's Align With View, or null
    /// when nothing is selected, or something inside a placed scene is. It keeps the angle it covers. One with no camera has that said by the command.
    /// </summary>
    public static string? Command(SceneSession session)
    {
        if (session is not { Name: { } scene, Selected: { } selected } || WholeScene.OwnerOf(selected) != selected)
        {
            return null;
        }

        var (eye, target) = session.Camera.Sight;
        var way = target - eye;
        if (way.Length() < Nearest)
        {
            target = eye + Vector3.Normalize(way) * Nearest;
        }

        return $"scene aim {CommandArguments.Written(scene)} {CommandArguments.Written(selected)} {Written(eye)} {Written(target)}";
    }

    /// <summary>Whether the selected entity has a camera to aim.</summary>
    public static bool CanAim(SceneSession session) =>
        session.Selected is { } selected && WholeScene.OwnerOf(selected) == selected && session.Whole?.Scene.Find(selected) is { } entity && Has(entity.Components);

    /// <summary>Draws the pyramid of every camera but the selected ones, which show their whole shape.</summary>
    public static void Draw(DebugCanvas debug, IReadOnlyList<PlacedEntity> placed, Func<PlacedEntity, bool> isSelected)
    {
        foreach (var entity in placed)
        {
            if (Has(entity.Components) && !isSelected(entity) && ComponentShapes.CameraOf(entity.Components[SceneCameraComponent.Name], entity.World) is { } camera)
            {
                new FrustumShape(Small(camera), ComponentShapes.View).Draw(debug, Line);
            }
        }
    }

    /// <summary>The same camera with its target near it. One with no perspective would be as wide as all it shows, so it's drawn as if it had.</summary>
    private static Camera Small(in Camera camera) => camera with
    {
        Target = camera.Position + Vector3.Normalize(camera.Target - camera.Position) * Reach,
        Size = 0f,
    };

    private static bool Has(IReadOnlyDictionary<string, JsonElement> components) =>
        components.TryGetValue(SceneCameraComponent.Name, out var camera) && camera.ValueKind != JsonValueKind.Null;

    private static string Written(Vector3 point) => string.Join(',', new[] { point.X, point.Y, point.Z }.Select(number => SceneTransform.Number(SnapGrid.Rounded(number))));
}
