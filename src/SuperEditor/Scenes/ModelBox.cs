using System.Numerics;
using Super;

namespace SuperEditor.Scenes;

/// <summary>The box round a model, counted from the origin of the entity that has it and lined up with its axes.</summary>
public readonly record struct ModelBox(Vector3 Min, Vector3 Max)
{
    /// <summary>The least a side has of the longest one, so that something flat can still be clicked.</summary>
    private const float Thinnest = 0.01f;

    /// <summary>The box round one of Super's built-in shapes, such as <c>cube</c>, or null for a name that's none of them.</summary>
    public static ModelBox? OfShape(string? name) => BuiltInShape.Named(name)?.Box;

    /// <summary>The cube one unit wide, moved to where the box is and made as big as it.</summary>
    public Matrix4x4 Matrix
    {
        get
        {
            var size = Max - Min;
            float least = MathF.Max(size.X, MathF.Max(size.Y, size.Z)) * Thinnest;
            return Matrix4x4.CreateScale(Vector3.Max(size, new Vector3(least))) * Matrix4x4.CreateTranslation((Min + Max) * 0.5f);
        }
    }
}

/// <summary>A shape that every game made with Super has, which a scene file names in place of a model of its own.</summary>
public sealed record BuiltInShape(string Name, ModelRef Model, ModelBox Box)
{
    public static IReadOnlyList<BuiltInShape> All { get; } =
    [
        Of("cube", ModelRef.Cube, Vector3.One),
        Of("sphere", ModelRef.Sphere, Vector3.One),
        Of("capsule", ModelRef.Capsule, new Vector3(1f, 2f, 1f)),
        Of("cylinder", ModelRef.Cylinder, Vector3.One),
        Of("cone", ModelRef.Cone, Vector3.One),
        Of("plane", ModelRef.Plane, new Vector3(1f, 0f, 1f)),
        Of("quad", ModelRef.Quad, new Vector3(1f, 1f, 0f)),
        Of("torus", ModelRef.Torus, new Vector3(1f, 0.25f, 1f)),
    ];

    /// <summary>The shape with this name, or null when the name is none of them. A name's case counts.</summary>
    public static BuiltInShape? Named(string? name) => All.FirstOrDefault(shape => shape.Name == name);

    /// <summary>All of them are centred on the origin.</summary>
    private static BuiltInShape Of(string name, ModelRef model, Vector3 size) => new(name, model, new ModelBox(size / -2f, size / 2f));
}
