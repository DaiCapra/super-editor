using System.Numerics;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>
/// What of an entity's transform is to be something else, in the numbers a scene file writes and counted from its parent.
/// What's null stays as it is, which in a running game may be another value on every tick.
/// </summary>
public readonly record struct TransformChange(Vector3? Position = null, Vector3? Rotation = null, Vector3? Scale = null)
{
    /// <summary>A change of one of the three, by the name it has in the file.</summary>
    public static TransformChange Of(string name, Vector3 value) => name switch
    {
        SceneTransform.Position => new TransformChange(Position: value),
        SceneTransform.Rotation => new TransformChange(Rotation: value),
        SceneTransform.Scale => new TransformChange(Scale: value),
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "A transform has no value by this name."),
    };

    /// <summary>What has to change for a transform to become another one, which is none of what's the same in both.</summary>
    public static TransformChange Between(TransformValues from, TransformValues to) => new(
        to.Position == from.Position ? null : to.Position,
        to.Rotation == from.Rotation ? null : to.Rotation,
        to.Scale == from.Scale ? null : to.Scale);

    /// <summary>The values that change, by name and in the order a transform is written in.</summary>
    public IReadOnlyList<(string Name, Vector3 Value)> Values
    {
        get
        {
            var values = new List<(string, Vector3)>(3);
            foreach (var (name, value) in new[] { (SceneTransform.Position, Position), (SceneTransform.Rotation, Rotation), (SceneTransform.Scale, Scale) })
            {
                if (value is { } changed)
                {
                    values.Add((name, changed));
                }
            }

            return values;
        }
    }

    /// <summary>What of this has a name that's wanted.</summary>
    public TransformChange Only(Func<string, bool> wanted) => new(
        wanted(SceneTransform.Position) ? Position : null,
        wanted(SceneTransform.Rotation) ? Rotation : null,
        wanted(SceneTransform.Scale) ? Scale : null);

    /// <summary>The change as a JSON object, such as <c>{ "position": [0, 1, 0] }</c>.</summary>
    public string Json => JsonValues.Object(Values.Select(value => (value.Name, SceneTransform.Json(value.Value))));

    /// <summary>
    /// The values that change, by name and as a scene file has each: a scale that's the same along each axis is one number,
    /// unless <paramref name="threeScales"/> are wanted.
    /// </summary>
    public IReadOnlyList<(string Name, string Json)> Written(bool threeScales) =>
        [.. Values.Select(value => (value.Name, value.Name == SceneTransform.Scale ? SceneTransform.ScaleJson(value.Value, threeScales) : SceneTransform.Json(value.Value)))];

    /// <summary>A change of the same values to what this transform has for them.</summary>
    public TransformChange Of(TransformValues values) => new(
        Position is null ? null : values.Position,
        Rotation is null ? null : values.Rotation,
        Scale is null ? null : values.Scale);

    /// <summary>This change along with what another one changes besides.</summary>
    public TransformChange Over(TransformChange other) =>
        new(Position ?? other.Position, Rotation ?? other.Rotation, Scale ?? other.Scale);

    /// <summary>A transform with this changed.</summary>
    public TransformValues Over(TransformValues values) =>
        new(Position ?? values.Position, Rotation ?? values.Rotation, Scale ?? values.Scale);
}
