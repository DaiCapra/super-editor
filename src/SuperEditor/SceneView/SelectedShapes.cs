using System.Numerics;
using System.Text.Json;
using Super;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>A shape of a placed entity, and the component it's of.</summary>
public sealed record PlacedShape(string Key, string Component, SceneShape Shape);

/// <summary>A field of a component with another value than the file has, while a point on its shape is dragged.</summary>
public sealed record TriedField(string Key, string Component, string Field, string Json);

/// <summary>
/// The shapes that show: those of the selected entities, and of what's inside the scenes they place. They're only worked
/// out again when something they're made from is another, so a picture that rests costs nothing.
/// </summary>
public sealed class SelectedShapes(ShapeHints hints)
{
    /// <summary>The most shapes that show at once. More would be a tangle nobody can read, and each is a hundred lines.</summary>
    public const int Most = 200;

    private IReadOnlyList<PlacedEntity>? _placed;
    private IReadOnlyList<string>? _selection;
    private TriedField? _tried;
    private int _hints;
    private int _components;

    /// <summary>The shapes as they were last worked out. It's a new list whenever any of them may be another.</summary>
    public IReadOnlyList<PlacedShape> Shown { get; private set; } = [];

    /// <summary>Keeps up with what's placed and selected.</summary>
    /// <param name="selection">What the owners of the entities with shapes are among. It's another list once it has changed.</param>
    /// <param name="tried">The value being tried, or null when none is.</param>
    /// <param name="components">Another number once a selected entity has other components, where <paramref name="placed"/> stays the same list then.</param>
    public void Update(IReadOnlyList<PlacedEntity> placed, IReadOnlyList<string> selection, TriedField? tried, int components = 0)
    {
        if (components == _components && ReferenceEquals(placed, _placed) && ReferenceEquals(selection, _selection) && tried == _tried && hints.Revision == _hints)
        {
            return;
        }

        (_placed, _selection, _tried, _hints, _components) = (placed, selection, tried, hints.Revision, components);
        if (selection.Count == 0)
        {
            // The same empty list, so letting go of what has no shape is no new picture.
            Shown = Shown.Count == 0 ? Shown : [];
            return;
        }

        var selected = selection.ToHashSet(StringComparer.Ordinal);
        PlacedShape[] shown = [.. placed.Where(one => selected.Contains(one.Owner) || selected.Contains(one.Key)).SelectMany(Of).Take(Most)];
        Shown = shown.Length == 0 && Shown.Count == 0 ? Shown : shown;
    }

    private IEnumerable<PlacedShape> Of(PlacedEntity placed)
    {
        foreach (var (name, written) in placed.Components)
        {
            if (written.ValueKind == JsonValueKind.Null)
            {
                continue;
            }

            var engine = ComponentShapes.All.FirstOrDefault(shape => shape.Component == name);
            var hinted = hints.Of(name);
            if (engine is null && hinted.Count == 0)
            {
                continue;
            }

            var json = _tried is { } tried && tried.Key == placed.Key && tried.Component == name
                ? ComponentShapes.With(written, tried.Field, tried.Json)
                : SceneComponent.AsObject(written);
            var component = new ShapedComponent(json, placed.Components, placed.World);
            foreach (var shape in hinted.Select(hint => ComponentShapes.Hinted(component, hint)).Prepend(engine?.Of(component)).OfType<SceneShape>())
            {
                yield return new PlacedShape(placed.Key, name, shape);
            }
        }
    }
}
