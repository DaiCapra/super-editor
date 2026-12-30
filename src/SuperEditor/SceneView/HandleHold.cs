using System.Numerics;
using Super;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// A part of a handle that was taken hold of, and what a drag of it makes of the selected entities. Everything is counted
/// from what the entities were and from where the mouse went down, never from the last tick, so nothing adds up over a long
/// drag. The number that the held part is for is the one that's rounded or goes in steps, on the entity the handle is on,
/// and the others do in the world what that one does.
/// </summary>
internal sealed class HandleHold
{
    private static readonly Dictionary<string, TransformValues> Nothing = [];

    private readonly ISceneSource _source;
    private readonly SceneCamera _camera;
    private readonly string? _scene;
    private readonly IReadOnlyList<string> _selection;
    private readonly Ray _from;
    private int _reading;

    /// <summary>The entity the handle is on, which isn't among <see cref="Entities"/> when it's under another selected one.</summary>
    private HandledEntity _lead;

    private HandleHold(ISceneSource source, SceneCamera camera, HandleTool tool, int part, Vector2 screen, Vector2 at, HandledEntity lead)
    {
        _source = source;
        _camera = camera;
        _scene = source.Scene;
        _selection = source.Selection;
        _reading = source.Reading;
        _from = camera.Current.Ray(at, screen);
        _lead = lead;
        Entities = source.Handled(source.SelectedTops);
        (Tool, Part, From) = (tool, part, at);
    }

    public HandleTool Tool { get; }

    /// <summary>The part of the handle that's held.</summary>
    public int Part { get; }

    /// <summary>Where on the screen the mouse went down.</summary>
    public Vector2 From { get; }

    /// <summary>What's changed, as it was: the selected entities that aren't under another, as each takes what's under it along.</summary>
    public IReadOnlyList<HandledEntity> Entities { get; private set; }

    private HandlePlace Place => new(_lead.Place, _lead.Parent, _lead.Values.Rotation);

    /// <summary>Takes hold of the part of the handle at a point of the screen, or gives null when there's none.</summary>
    public static HandleHold? Take(ISceneSource source, SceneCamera camera, HandleTool tool, Vector2 screen, Vector2 at) =>
        source.HandleIn(source.Placed) is { } place
        && SceneHandle.At(tool, camera.Current, screen, place, at) is { } part
        && LeadOf(source) is { } lead
            ? new HandleHold(source, camera, tool, part, screen, at, lead)
            : null;

    /// <summary>
    /// Whether there's still something to drag: the same scene and the same selection, in what's shown now. Files that were
    /// read again in the meantime are what it counts from then.
    /// </summary>
    public bool Holds(ISceneSource now)
    {
        if (!ReferenceEquals(now, _source) || _source.Scene != _scene || !ReferenceEquals(_source.Selection, _selection) || !_source.Has(_lead))
        {
            return false;
        }

        if (_source.Reading != _reading)
        {
            // Where the files have everything, and not where the drag shows it.
            _source.StopTrying();
            if (LeadOf(_source) is not { } lead)
            {
                return false;
            }

            _reading = _source.Reading;
            _lead = lead;
            Entities = _source.Handled(_source.SelectedTops);
        }

        return true;
    }

    /// <summary>Shows everything as it was before the drag.</summary>
    public void GiveUp() => _source.StopTrying();

    /// <summary>
    /// The transforms that a drag to a point of the screen gives, by the entities' paths, or null when that says nothing
    /// useful, such as over the horizon an arrow points at. An entity it leaves as it was isn't among them.
    /// </summary>
    /// <param name="step">How much at a time the number changes, or null for freely.</param>
    public IReadOnlyDictionary<string, TransformValues>? To(Vector2 screen, Vector2 at, float? step)
    {
        var camera = _camera.Current;
        var sight = camera.Ray(at, screen);
        return Tool switch
        {
            HandleTool.Rotate => RotateHandle.Turned(camera, screen.Y, Place, Part, _from, sight) is { } degrees ? Turned(degrees, step) : null,
            HandleTool.Scale when Part == ScaleHandle.All => Scaled(ScaleHandle.Times(From, at), step),
            HandleTool.Scale => ScaleHandle.Times(camera, screen.Y, Place, Part, _from, sight) is { } times ? Scaled(times, step) : null,
            _ => Moved(sight, step),
        };
    }

    /// <summary>
    /// How fast a drag from one point of the screen to another in this time takes the entity along, or null when it doesn't
    /// or that says nothing useful. It counts every bit of the way, also for a drag that goes in steps.
    /// </summary>
    public Fling? Speed(Vector2 screen, Vector2 from, Vector2 to, float seconds)
    {
        if (seconds <= 0f)
        {
            return null;
        }

        var camera = _camera.Current;
        var (before, now) = (camera.Ray(from, screen), camera.Ray(to, screen));
        var way = Vector3.Normalize(Place.Unit(Part % 3));
        return Tool switch
        {
            HandleTool.Move when MoveHandle.Along(Place.Origin, way, before, now) is { } along => Fling.Of(way * (along / seconds), Vector3.Zero),
            HandleTool.Rotate when RotateHandle.Turned(camera, screen.Y, Place, Part, before, now) is { } degrees =>
                Fling.Of(Vector3.Zero, RotateHandle.Ring(Place, Part).Axis * (float.DegreesToRadians(degrees) / seconds)),
            _ => null,
        };
    }

    private static HandledEntity? LeadOf(ISceneSource source) => source.Selected is { } key ? source.Handled([key]).FirstOrDefault() : null;

    private IReadOnlyDictionary<string, TransformValues>? Moved(Ray sight, float? step)
    {
        var place = Place;
        var unit = place.Unit(Part);
        var way = Vector3.Normalize(unit);
        if (MoveHandle.Along(place.Origin, way, _from, sight) is not { } along)
        {
            return null;
        }

        float length = unit.Length();
        float from = _lead.Values.Position[Part];
        float to = SnapGrid.Rounded(from + Stepped(along / length, step), length);
        return to == SnapGrid.Rounded(from, length)
            ? Nothing
            : Changed(
                _lead.Values with { Position = _lead.Values.Position.WithElement(Part, to) },
                entity => entity.Moved(unit * (to - from)));
    }

    private IReadOnlyDictionary<string, TransformValues> Turned(float degrees, float? step)
    {
        // A tenth of a degree is less than a pixel of the mouse turns.
        float by = Stepped(degrees, step ?? 0.1f) % 360f;
        if (by == 0f)
        {
            return Nothing;
        }

        var place = Place;
        var axis = RotateHandle.Ring(place, Part).Axis;
        var rotation = _lead.Values.Rotation;
        return Changed(
            _lead.Values with { Rotation = rotation.WithElement(Part, SceneAngles.Tidy((double)rotation[Part] + by)) },
            entity => entity.Turned(place.Origin, axis, by));
    }

    private IReadOnlyDictionary<string, TransformValues> Scaled(float times, float? step)
    {
        // For all three axes it's the biggest that goes in steps, and the others keep their share of it.
        var scale = Vector3.Abs(_lead.Values.Scale);
        float from = Part == ScaleHandle.All ? MathF.Max(scale.X, MathF.Max(scale.Y, scale.Z)) : scale[Part];
        float to = MathF.Max(from * times, MathF.Min(from, HandledEntity.LeastScale));
        if (step is { } each)
        {
            float most = MathF.Max(MathF.Floor((from - HandledEntity.LeastScale) / each), 0f);
            to = from + MathF.Max(MathF.Round((from * times - from) / each), -most) * each;
        }

        to = SnapGrid.RoundedScale(to);
        return from == 0f || to == SnapGrid.RoundedScale(from) ? Nothing : Changed(_lead.Scaled(Part, to / from), entity => entity.Scaled(Part, to / from));
    }

    private static float Stepped(float by, float? step) => step is { } each ? MathF.Round(by / each) * each : by;

    /// <summary>What becomes of each entity: this for the one the handle is on, and for the others what they do along with it.</summary>
    private Dictionary<string, TransformValues> Changed(TransformValues lead, Func<HandledEntity, TransformValues> along)
    {
        var changed = new Dictionary<string, TransformValues>(Entities.Count, StringComparer.Ordinal);
        foreach (var entity in Entities)
        {
            var values = entity.Path == _lead.Path ? lead : along(entity);
            if (values != entity.Values)
            {
                changed.Add(entity.Path, values);
            }
        }

        return changed;
    }
}
