using SuperEditor.Live;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// The running game as it is now. One entity is selected at a time, by its id, and <see cref="LiveMoves"/> says where a change
/// to its place goes: to the scene's file as well, or only to the game.
/// </summary>
public sealed class LiveSceneSource(LiveMoves moves, SceneCamera camera) : ISceneSource
{
    private readonly LiveView _view = moves.View;

    private LiveScene Shown => _view.Scene;

    /// <summary>Where a change to the place of the selected entity goes, or null when nothing with a place is selected.</summary>
    public LivePlace? Goes => Selected is { } id ? moves.PlaceOf(id) : null;

    /// <summary>Whether the selected entity can be moved.</summary>
    public bool CanMove => Selected is { } id && Shown.CountedFrom(id) is not null;

    /// <summary>Whether the selected entity can be flung: physics moves it, and the game can hold it still until then.</summary>
    public bool CanFling => Selected is { } id && moves.CanFling(id);

    public IReadOnlyList<PlacedEntity> Placed => Shown.Placed;

    public int Revision => Shown.Shape;

    public string? Scene => null;

    public int Reading => 0;

    public string? Selected => _view.Selected;

    public IReadOnlyList<string> Selection => _view.Selection;

    public IReadOnlyList<string> SelectedTops => Selection;

    public int Components => _view.Entity?.Rest ?? 0;

    /// <summary>A size of a component is changed in the properties here, where it's said that only the game gets it.</summary>
    public bool HasShapePoints => false;

    public bool IsSelected(string key) => key == Selected;

    public bool IsWithinSelection(string key) => Selected is { } id && Shown.IsWithin(key, id);

    public TransformValues? ValuesOf(string key) => Shown.ValuesOf(key);

    public HandlePlace? HandleIn(IReadOnlyList<PlacedEntity> placed) =>
        CanMove ? MoveHandle.Of(placed, Selected!, ValuesOf(Selected!)!.Value) : null;

    public IReadOnlyList<HandledEntity> Handled(IReadOnlyList<string> keys)
    {
        var found = new List<HandledEntity>(keys.Count);
        foreach (string id in keys)
        {
            if (Shown.CountedFrom(id) is { } parent && Shown.ValuesOf(id) is { } values)
            {
                found.Add(new HandledEntity(id, values, parent) { Under = Shown.Find(id)?.Parent });
            }
        }

        return found;
    }

    /// <summary>One that the game has put under another entity counts its place from there, so a drag that began before that means nothing any more.</summary>
    public bool Has(HandledEntity entity) => Shown.CountedFrom(entity.Path) is not null && Shown.Find(entity.Path)?.Parent == entity.Under;

    public void Try(IReadOnlyDictionary<string, TransformValues> transforms, IReadOnlyList<HandledEntity> from)
    {
        foreach (var entity in from)
        {
            if (transforms.TryGetValue(entity.Path, out var values) && TransformChange.Between(entity.Values, values) is { Values.Count: > 0 } change)
            {
                Shown.Try(entity.Path, change);
                return;
            }
        }

        Shown.StopTrying();
    }

    public void StopTrying() => Shown.StopTrying();

    /// <summary>Sends the change to where it's kept and to the game. It goes on showing until the game has it.</summary>
    public bool Drop()
    {
        if (Shown.Tried is not var (id, change))
        {
            return false;
        }

        moves.Set(id, change);
        return true;
    }

    /// <summary>
    /// Lets go of the selected entity where it's tried and has it fly off, in the game alone: the file says where it
    /// starts, and that's still so.
    /// </summary>
    public void Fling(Fling fling)
    {
        if (Selected is { } id && Shown.ValuesOf(id) is { } values)
        {
            var change = Shown.Tried is var (tried, by) && tried == id ? by : new TransformChange(Position: values.Position);
            moves.Fling(id, change, fling.Velocity, fling.Spin);
        }
    }

    public void Click(string? key, bool more, string? inside = null)
    {
        if (key is not null || !more)
        {
            _view.Select(key, reveal: true);
        }
    }

    /// <summary>Selects the last thing in the box, as there's only ever one.</summary>
    public void SelectIn(IReadOnlyList<string> keys, bool more) => Click(keys.LastOrDefault(), more);

    public void RevealSelected() => _view.Select(Selected, reveal: true);

    public void FrameSelection()
    {
        if ((ScenePlacement.Bounds(Placed, placed => IsWithinSelection(placed.Key)) ?? ScenePlacement.Bounds(Placed, _ => true)) is { } bounds)
        {
            camera.Frame(bounds.Center, bounds.Radius);
        }
    }

    public void DropToFloor()
    {
        var handled = Handled(Selection);
        Change(FloorDrop.Of(Placed, handled, key => handled.FirstOrDefault(entity => Shown.IsWithin(key, entity.Path))?.Path), handled);
    }

    /// <summary>Puts the selected entity at the nearest place of the snap grid, counted from its parent.</summary>
    public void Snap(float step)
    {
        var handled = Handled(Selection);
        Change(handled.ToDictionary(entity => entity.Path, entity => entity.Values with { Position = SnapGrid.Nearest(entity.Values.Position, step) }), handled);
    }

    private void Change(IReadOnlyDictionary<string, TransformValues> transforms, IReadOnlyList<HandledEntity> from)
    {
        Try(transforms, from);
        Drop();
    }
}
