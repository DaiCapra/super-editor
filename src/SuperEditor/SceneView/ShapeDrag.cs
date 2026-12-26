using System.Numerics;
using Super;
using SuperEditor.Commands;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>Which shapes show, and which point of them is lit.</summary>
/// <param name="Shapes">The shapes, which are another list once any of them may have changed.</param>
/// <param name="Points">The key of the entity whose shapes have points to drag, or null when none has.</param>
/// <param name="Lit">The point under the mouse or being dragged: which shape's, and which of that one's.</param>
public readonly record struct ShapesLook(IReadOnlyList<PlacedShape>? Shapes, string? Points, (int Shape, int Point)? Lit);

/// <summary>
/// Changes a size that a component has, such as a light's range, by a point on its shape. While the point is held the shape
/// shows as the mouse has it and no file is touched, and letting go sends one command. Only the shapes of the entity that
/// was picked last have points, and none of what's inside a placed scene, as that's another file's. In the running game the
/// shapes show without points.
/// </summary>
public sealed class ShapeDrag(SceneSources sources, SceneSession session, ICommandRunner commands, RecordFolder? records)
{
    /// <summary>How far from the middle of a point the mouse is still on it, in interface units.</summary>
    public const float Reach = 7f;

    /// <summary>How wide a point is, and how many lines fill it.</summary>
    private const float PointSize = 8f;
    private const int PointLines = 6;

    /// <summary>
    /// How far a point has to be from the middle of its shape on the screen to show. The points of a shape that's small
    /// there would lie over each other and over the handle.
    /// </summary>
    private const float Closest = 16f;

    private static readonly DebugLook Line = new(Thickness: 1.5f);

    private readonly ShapeHints _hints = new(records);
    private SelectedShapes? _selected;
    private Hold? _hold;
    private (int Shape, int Point)? _over;

    /// <summary>A point that's held.</summary>
    /// <param name="From">The line of sight the mouse went down on, and <paramref name="At"/> where that is on the screen.</param>
    private sealed record Hold(
        (int Shape, int Point) Lit, PlacedShape Shape, ShapeGrip Grip, Ray From, Vector2 At, string? Scene, IReadOnlyList<string> Selection)
    {
        public int Revision { get; set; }

        public TriedField? Tried { get; set; }
    }

    /// <summary>Whether a point is held.</summary>
    public bool Holds => _hold is not null;

    /// <summary>The key of the entity whose shapes have points, or null when none has.</summary>
    private string? Pointed => sources.Now is { HasShapePoints: true } now ? now.Selected : null;

    /// <summary>Reads what a game says of its own components again when it says something else.</summary>
    public void Refresh() => _hints.Refresh();

    /// <summary>What to draw for the selected ones of these entities.</summary>
    public ShapesLook LookOf(IReadOnlyList<PlacedEntity> placed) => new(ShapesOf(placed), Pointed, _hold?.Lit ?? _over);

    private IReadOnlyList<PlacedShape> ShapesOf(IReadOnlyList<PlacedEntity> placed)
    {
        _selected ??= new SelectedShapes(_hints);
        _selected.Update(placed, sources.Now.Selection, _hold?.Tried, sources.Now.Components);
        return _selected.Shown;
    }

    /// <summary>Lights the point under the mouse, if any, and says whether there's one. Null is for a mouse that's elsewhere.</summary>
    public bool Hover(IReadOnlyList<PlacedEntity> placed, Vector2 screen, Vector2? at)
    {
        _over = at is { } point ? PointAt(ShapesOf(placed), session.Camera.Current, screen, point) : null;
        return _over is not null;
    }

    /// <summary>Takes hold of the point of a shape there, and says whether there was one.</summary>
    public bool Take(IReadOnlyList<PlacedEntity> placed, Vector2 screen, Vector2 at)
    {
        var shapes = ShapesOf(placed);
        var camera = session.Camera.Current;
        if (PointAt(shapes, camera, screen, at) is { } lit)
        {
            var shape = shapes[lit.Shape];
            _hold = new Hold(lit, shape, shape.Shape.Grips[lit.Point], camera.Ray(at, screen), at, session.Name, session.Selection) { Revision = session.Revision };
        }

        return Holds;
    }

    /// <summary>
    /// Shows the shape as a drag to this point has it, in whole steps from what it was with <paramref name="step"/>. Where
    /// the mouse says nothing useful it stays as it was last. It's false once there's nothing to drag.
    /// </summary>
    public bool To(IReadOnlyList<PlacedEntity> placed, Vector2 screen, Vector2 at, float? step)
    {
        if (_hold is not { } hold || !StillThere(hold, placed))
        {
            GiveUp();
            return false;
        }

        var grip = hold.Grip;
        if (at == hold.At)
        {
            hold.Tried = null;
        }
        else if (MoveHandle.Along(grip.At, grip.Way, session.Camera.Current.Ray(at, screen)) - MoveHandle.Along(grip.At, grip.Way, hold.From) is { } along)
        {
            float number = Changed(grip, along * grip.PerUnit, step);
            hold.Tried = number == grip.Number ? null : new TriedField(hold.Shape.Key, hold.Shape.Component, grip.Field, grip.Json(number));
        }

        return true;
    }

    /// <summary>Lets go, with one command that writes the number it shows, and says whether it sent one: for one that's as it was it needs none.</summary>
    public bool Drop()
    {
        var hold = _hold;
        _hold = null;
        if (hold is not { Tried: { } tried, Scene: { } scene })
        {
            return false;
        }

        commands.Run(SceneValue.Command(scene, tried.Key, $"{tried.Component}.{tried.Field}", tried.Json));
        return true;
    }

    /// <summary>Lets go with the shape back as it was and nothing sent.</summary>
    public void GiveUp() => _hold = null;

    /// <summary>
    /// Whether it's still the same scene and selection, and the entity still has the component where the files were read
    /// again meanwhile. The number then goes on from what it was when it was taken hold of.
    /// </summary>
    private bool StillThere(Hold hold, IReadOnlyList<PlacedEntity> placed)
    {
        if (Pointed is null || session.Name != hold.Scene || !ReferenceEquals(session.Selection, hold.Selection))
        {
            return false;
        }

        if (session.Revision != hold.Revision)
        {
            hold.Revision = session.Revision;
            return ScenePlacement.Find(placed, hold.Shape.Key)?.Components.ContainsKey(hold.Shape.Component) == true;
        }

        return true;
    }

    private static float Changed(ShapeGrip grip, float by, float? step)
    {
        float from = grip.Number;
        float least = MathF.Min(from, ShapeGrip.Least);
        if (step is { } each)
        {
            return SnapGrid.Rounded(from + MathF.Max(MathF.Round(by / each), MathF.Ceiling((least - from) / each)) * each, 1f / grip.PerUnit);
        }

        float to = SnapGrid.Rounded(MathF.Max(from + by, least), 1f / grip.PerUnit);
        return to == SnapGrid.Rounded(from, 1f / grip.PerUnit) ? from : to;
    }

    /// <summary>The point nearest to a place on the screen, or null when none is there.</summary>
    private (int Shape, int Point)? PointAt(IReadOnlyList<PlacedShape> shapes, in Camera camera, Vector2 screen, Vector2 at)
    {
        (int, int)? found = null;
        string? pointed = Pointed;
        float nearest = Reach;
        for (int i = 0; i < shapes.Count; i++)
        {
            for (int j = 0; shapes[i].Key == pointed && j < shapes[i].Shape.Grips.Count; j++)
            {
                if (Pixel(shapes[i].Shape.Grips[j], camera, screen) is { } pixel && Vector2.Distance(pixel, at) is var distance && distance < nearest)
                {
                    (found, nearest) = ((i, j), distance);
                }
            }
        }

        return found;
    }

    /// <summary>
    /// Where a point shows, or null when it doesn't: it's behind the camera, too near the middle of its shape, or a drag of
    /// it would go nearly straight away from the camera.
    /// </summary>
    private static Vector2? Pixel(ShapeGrip grip, in Camera camera, Vector2 screen) =>
        camera.Pixel(grip.At, screen) is { } pixel
        && Vector3.Cross(HandleSize.Sight(camera, grip.At), grip.Way).Length() >= MoveHandle.EndOn
        && (camera.Pixel(grip.At - grip.Way * (grip.Number / grip.PerUnit), screen) is not { } middle || Vector2.Distance(pixel, middle) >= Closest)
            ? pixel
            : null;

    /// <summary>Draws the shapes, and the points that can be dragged over them.</summary>
    /// <param name="screen">The size of the picture in interface units, which the points are sized against.</param>
    public static void Draw(DebugCanvas debug, in Camera camera, Vector2 screen, ShapesLook look)
    {
        var shapes = look.Shapes ?? [];
        foreach (var shape in shapes)
        {
            shape.Shape.Draw(debug, Line);
        }

        if (screen.X <= 0f || screen.Y <= 0f)
        {
            return;
        }

        var forward = Vector3.Normalize(camera.Target - camera.Position);
        var right = Vector3.Normalize(Vector3.Cross(forward, camera.Up));
        var up = Vector3.Cross(right, forward);
        for (int i = 0; i < shapes.Count; i++)
        {
            for (int j = 0; shapes[i].Key == look.Points && j < shapes[i].Shape.Grips.Count; j++)
            {
                var grip = shapes[i].Shape.Grips[j];
                bool lit = look.Lit == (i, j);
                if ((lit || Pixel(grip, camera, screen) is not null) && HandleSize.UnitAt(camera, screen.Y, grip.At) is { } unit)
                {
                    float size = (lit ? PointSize * 1.4f : PointSize) * unit;
                    for (int line = 0; line < PointLines; line++)
                    {
                        var row = grip.At + up * (size * ((line + 0.5f) / PointLines - 0.5f));
                        debug.Line(row - right * (size / 2f), row + right * (size / 2f), lit ? Color.White : shapes[i].Shape.Color, new DebugLook(Thickness: 2f, OnTop: true));
                    }
                }
            }
        }
    }
}
