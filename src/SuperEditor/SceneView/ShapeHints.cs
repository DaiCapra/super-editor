using SuperEditor.Files;
using SuperEditor.Properties;
using SuperEditor.Records;

namespace SuperEditor.SceneView;

/// <summary>A field that a component's schema says to draw in the scene view.</summary>
/// <param name="IsBox">Whether it's the size of a box, and else the radius of a ball.</param>
/// <param name="Default">What it is when a file says nothing, as JSON, or null when it has to be written.</param>
public sealed record ShapeHint(string Field, bool IsBox, string? Default);

/// <summary>
/// Which fields of a game's own components have a shape, as the schema the game writes says with
/// <c>"x-super": { "shape": "radius" }</c> or <c>{ "shape": "box" }</c>.
/// </summary>
public sealed class ShapeHints(RecordFolder? records)
{
    private readonly ComponentSchemas _schemas = new(records);
    private readonly Dictionary<string, IReadOnlyList<ShapeHint>> _of = new(StringComparer.Ordinal);

    /// <summary>Rises each time the hints may be others.</summary>
    public int Revision => _schemas.Revision;

    /// <summary>Reads the schema when its file is another one than it was.</summary>
    public void Refresh()
    {
        int before = Revision;
        _schemas.Refresh();
        if (Revision != before)
        {
            _of.Clear();
        }
    }

    /// <summary>The fields of a component that have a shape, or none for one the schema doesn't know.</summary>
    public IReadOnlyList<ShapeHint> Of(string component)
    {
        if (!_of.TryGetValue(component, out var hints))
        {
            _of[component] = hints = _schemas.Of(component)?.Fields is { } fields ? [.. fields.Names.Select(name => Hint(name, fields.Field(name))).OfType<ShapeHint>()] : [];
        }

        return hints;
    }

    private static ShapeHint? Hint(string name, FieldSchema? field) => JsonValues.TextOf(field?.Hint("shape")) switch
    {
        "radius" => new ShapeHint(name, false, field!.Default?.GetRawText()),
        "box" => new ShapeHint(name, true, field!.Default?.GetRawText()),
        _ => null,
    };
}
