using System.Numerics;
using SuperEditor.Live;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// The running game as it is now. Its entities are selected by their ids, and <see cref="LiveMoves"/> says where a change
/// to its place goes: to the scene's file as well, or only to the game.
/// </summary>
public sealed class LiveSceneSource(LiveMoves moves, SceneCamera camera) : ISceneSource
{
    private readonly LiveView _view = moves.View;

    private LiveScene Shown => _view.Scene;

    private (IReadOnlyList<string> Selection, int Shape) _topsOf = ([], -1);
    private IReadOnlyList<string> _tops = [];

    /// <summary>Where a change to the place of the selected entities goes, or null when nothing with a place is selected.</summary>
    public LivePlace? Goes => moves.PlaceOf(SelectedTops);

    /// <summary>Whether the selected entity can be moved.</summary>
    public bool CanMove => Selected is { } id && Shown.CountedFrom(id) is not null;

    /// <summary>Whether the selected entities can be flung: physics moves them, and the game can hold them still until then.</summary>
    public bool CanFling => SelectedTops.Count > 0 && SelectedTops.All(moves.CanFling);

    public IReadOnlyList<PlacedEntity> Placed => Shown.Placed;

    public int Revision => Shown.Shape;

    public string? Scene => null;

    public int Reading => 0;

    public string? Selected => _view.Selected;

    public IReadOnlyList<string> Selection => _view.Selection;

    public IReadOnlyList<string> SelectedTops
    {
        get
        {
            if (!ReferenceEquals(_topsOf.Selection, Selection) || _topsOf.Shape != Shown.Shape)
            {
                _topsOf = (Selection, Shown.Shape);
                _tops = [.. Selection.Where(id => Shown.Find(id)?.Parent is not { } above || !IsWithinSelection(above))];
            }

            return _tops;
        }
    }

    public int Components => _view.Entity?.Rest ?? 0;

    /// <summary>A size of a component is changed in the properties here, where it's said that only the game gets it.</summary>
    public bool HasShapePoints => false;

    public bool IsSelected(string key) => _view.IsSelected(key);

    public bool IsWithinSelection(string key) => Selection.Count > 0 && Shown.IsWithin(key, _view.IsSelected);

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
        var changes = new Dictionary<string, TransformChange>(StringComparer.Ordinal);
        foreach (var entity in from)
        {
            if (transforms.TryGetValue(entity.Path, out var values) && TransformChange.Between(entity.Values, values) is { Values.Count: > 0 } change)
            {
                changes[entity.Path] = change;
            }
        }

        Shown.Try(changes);
    }

    public void StopTrying() => Shown.StopTrying();

    /// <summary>Sends the change to where it's kept and to the game. It goes on showing until the game has it.</summary>
    public bool Drop()
    {
        if (Shown.Tried is not { } changes)
        {
            return false;
        }

        moves.Set(changes);
        return true;
    }

    /// <summary>
    /// Lets go of the selected entities where they're tried and has them fly off, in the game alone: the file says where they
    /// start, and that's still so. Those that were turned round another go on round it.
    /// </summary>
    public void Fling(Fling fling)
    {
        if (Selected is not { } selected || Shown.Find(selected) is not { } middle)
        {
            return;
        }

        var flights = new Dictionary<string, (TransformChange, Vector3, Vector3)>(StringComparer.Ordinal);
        foreach (string id in SelectedTops)
        {
            if (Shown.ValuesOf(id) is { } values && Shown.Find(id) is { } placed)
            {
                var change = Shown.Tried?.TryGetValue(id, out var by) == true ? by : new TransformChange(Position: values.Position);
                flights[id] = (change, fling.Velocity + Vector3.Cross(fling.Spin, placed.World.Translation - middle.World.Translation), fling.Spin);
            }
        }

        moves.Fling(flights);
    }

    public void Click(string? key, bool more, string? inside = null)
    {
        if (!more)
        {
            _view.Select(key, reveal: true);
        }
        else if (key is not null)
        {
            _view.Pick(key, reveal: true);
        }
    }

    public void SelectIn(IReadOnlyList<string> keys, bool more)
    {
        if (keys.Count == 0)
        {
            Click(null, more);
        }
        else
        {
            _view.SelectSeveral(more ? [.. Selection.Except(keys), .. keys] : keys, reveal: true);
        }
    }

    public void RevealSelected() => _view.SelectSeveral(Selection, reveal: true);

    public void FrameSelection()
    {
        if ((ScenePlacement.Bounds(Placed, placed => IsWithinSelection(placed.Key)) ?? ScenePlacement.Bounds(Placed, _ => true)) is { } bounds)
        {
            camera.Frame(bounds.Center, bounds.Radius);
        }
    }

    public void DropToFloor()
    {
        var handled = Handled(SelectedTops);
        Change(FloorDrop.Of(Placed, handled, key => handled.FirstOrDefault(entity => Shown.IsWithin(key, entity.Path))?.Path), handled);
    }

    /// <summary>Puts each selected entity at the nearest place of the snap grid, counted from its parent.</summary>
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
