using System.Numerics;
using Super;
using SuperEditor.Scenes;
using SuperEditor.Settings;

namespace SuperEditor.SceneView;

/// <summary>
/// The game inside the scene view: a world with a stand-in for each thing the open scene places, lit by the editor's
/// own sun and seen from the editor's own camera. It only shows what the <see cref="SceneSession"/> holds, the way the
/// <see cref="EditorSettings"/> say and in the <see cref="DrawMode"/> the toolbar has picked, with the handle that a <see cref="MoveDrag"/> moves the selected entity by. It
/// builds its world again when the session has read the files again, and only moves what's in it while a place is tried.
/// </summary>
public sealed class SceneViewGame(World world, Graphics graphics, SceneSession session, EditorSettings settings, SceneDrawing drawing, MoveDrag move) : IGame
{
    /// <summary>How far round the camera the sharpest of the sun's shadows reach, against how far away its pivot is.</summary>
    private const float ShadowReach = 0.75f;

    /// <summary>A sun narrow enough for a shadow to show where a thing's edge is.</summary>
    private const float SunSize = 0.03f;

    /// <summary>An even grey sky: it's what lights the sides the sun doesn't reach, and what shows behind the scene.</summary>
    internal static readonly Sky Sky = new(new SkySettings
    {
        Zenith = new Vector3(0.15f, 0.16f, 0.19f),
        Horizon = new Vector3(0.27f, 0.28f, 0.3f),
        Ground = new Vector3(0.13f, 0.13f, 0.14f),
    });

    internal static readonly Sun Sun = new(new Vector3(-0.5f, 1.3f, 0.8f), new Vector3(2.6f));

    /// <summary>
    /// The sky of the unlit mode: as bright from every side, so a thing is one colour all over. Super has no way to draw
    /// a thing unlit, so it's lit evenly, by a sky and no sun.
    /// </summary>
    internal static readonly Sky EvenSky = new(new SkySettings
    {
        Zenith = new Vector3(EvenLight),
        Horizon = new Vector3(EvenLight),
        Ground = new Vector3(EvenLight),
    });

    private const float EvenLight = 0.55f;

    /// <summary>The edges of things: light where nothing solid is behind them, and dark over what's shaded.</summary>
    private static readonly Color EdgesOverShaded = new(0f, 0f, 0f, 0.7f);
    private static readonly DebugLook Edge = new(Thickness: 1.5f);

    private static readonly Color Selection = Color.Hex("#FF9D2E");
    private static readonly Color SelectionInside = Selection with { A = 0.45f };
    private static readonly Vector3 MissingColor = new(0.85f, 0.2f, 0.6f);
    private static readonly Color MissingInk = Color.Hex("#EE7CCB");
    private static readonly DebugLook Outline = new(Thickness: 2f, OnTop: true);

    /// <summary>The world's entity for each of <see cref="_placed"/>, by its key.</summary>
    private readonly Dictionary<string, Entity> _shown = new(StringComparer.Ordinal);
    private readonly SceneRedraw _redraw = new();
    private Entity _sky;
    private Entity _light;
    private int _revision = -1;

    /// <summary>The mode the picture is drawn in, which the world was built for.</summary>
    private DrawMode _mode;

    /// <summary>Whether the sun and the sky light the world, or null before anything does.</summary>
    private bool? _lit;

    /// <summary>
    /// What the world holds, as it was taken from the session. The outlines and the handle are drawn from it too, so
    /// they never run ahead of what they're round.
    /// </summary>
    private IReadOnlyList<PlacedEntity> _placed = [];
    private WholeScene? _whole;
    private HandleLook _handle;

    /// <summary>How many times the world was built from the scene.</summary>
    public int Builds { get; private set; }

    /// <summary>How many frames the picture was drawn, for a test to look at.</summary>
    public int Frames => _redraw.Frames;

    /// <summary>
    /// Whether the picture has to be drawn again: something it shows changed, or it hasn't settled since. A change to
    /// the files or to an effect counts once this game's next tick has taken it.
    /// </summary>
    public bool WantsFrame => _redraw.Wants(Look);

    /// <summary>How the picture is drawn, for a test to look at.</summary>
    public Graphics Graphics => graphics;

    /// <summary>What the picture is of, for a test to look at.</summary>
    public World World => world;

    public void Load()
    {
        _sky = world.Spawn(Sky);
        _light = world.Spawn(Sun, SunShadows());

        // The first frame is drawn before the first tick, so it can't wait for that.
        TakeOver();
    }

    public void Update(GameTime time) => TakeOver();

    /// <summary>Takes over what the picture is drawn from as the session, the drag and the settings have it now.</summary>
    private void TakeOver()
    {
        // A mode with nothing solid in it has another world: one without the stand-ins.
        var mode = drawing.Mode;
        bool rebuilt = SceneDrawing.IsSolid(mode) != SceneDrawing.IsSolid(_mode);
        _mode = mode;
        if (_revision != session.Revision || rebuilt)
        {
            Build();
        }
        else if (!ReferenceEquals(_placed, session.Placed))
        {
            Move();
        }

        _handle = move.Look;
        world.Get<Shadows>(_light) = SunShadows();
        Light(mode);

        // The effects someone can choose, which the next frame follows. What SceneViewport started the picture with
        // decides the rest. Unlit has none of what shades one thing by another.
        bool lit = mode != DrawMode.Unlit;
        graphics.Shadowing.SunShadows = lit && settings.SunShadows;
        graphics.Shadowing.ContactShadows = lit && settings.ContactShadows;
        graphics.Lighting.AmbientOcclusion = lit && settings.AmbientOcclusion;
        graphics.Lighting.Specular = lit;

        // The history only smooths the occlusion's grain, so it has nothing to do without it.
        graphics.Lighting.OcclusionHistory = graphics.Lighting.AmbientOcclusion;
        graphics.Screen.AntiAliasing = settings.AntiAliasing;

        // Kept to what the picture can be drawn at. One that isn't a number leaves it as it is.
        if (!float.IsNaN(settings.RenderScale))
        {
            graphics.Screen.RenderScale = Math.Clamp(settings.RenderScale, 0.5f, 1f);
        }
    }

    /// <summary>Lights the world for a mode: by the sun and the sky, or evenly from every side for the unlit one.</summary>
    private void Light(DrawMode mode)
    {
        bool lit = mode != DrawMode.Unlit;
        if (lit != _lit)
        {
            world.Get<Sky>(_sky) = lit ? Sky : EvenSky;
            world.Get<Sun>(_light) = lit ? Sun : Sun with { Color = Vector3.Zero };
            _lit = lit;
        }
    }

    /// <summary>Shadows that stay sharp on what the camera looks at, from however far away that is.</summary>
    private Shadows SunShadows() => new(MathF.Max(session.Camera.Distance * ShadowReach, 2f), Cascades: 3, SunSize: SunSize);

    /// <summary>
    /// What a frame drawn now shows. What <see cref="Update"/> takes over is read from where it put it, not from the
    /// settings or the session, as those may be a tick ahead of the picture.
    /// </summary>
    private SceneLook Look => new(
        session.Camera.Current,
        session.Camera.Distance,
        world.Get<Shadows>(_light),
        _revision,
        _placed,
        _handle,
        session.Selected,
        session.Selection,
        settings.ShowGrid,
        graphics.Shadowing.SunShadows,
        graphics.Shadowing.ContactShadows,
        graphics.Lighting.AmbientOcclusion,
        graphics.Screen.AntiAliasing,
        graphics.Screen.RenderScale,
        _mode);

    public void Draw(View view)
    {
        _redraw.Drew(Look);
        var camera = session.Camera.Current;
        view.Camera(in camera);
        if (settings.ShowGrid)
        {
            SceneGrid.Draw(view.Debug, session.Camera);
        }

        string? selected = session.Selected;
        bool edges = SceneDrawing.HasEdges(_mode);
        foreach (var placed in _placed)
        {
            if (edges && placed.Look is PlacedLook.Model or PlacedLook.Missing && placed.Box is { } solid)
            {
                view.Debug.Box(solid, SceneDrawing.IsSolid(_mode) ? EdgesOverShaded : InkOf(placed), Edge);
            }

            if (placed.Look == PlacedLook.Marker)
            {
                view.Debug.Axes(placed.World, PlacedEntity.MarkerSize);
            }

            if (placed.Box is { } box && session.IsWithinSelection(placed.Owner))
            {
                view.Debug.Box(box, session.IsSelected(placed.Owner) ? Selection : SelectionInside, Outline);
            }
        }

        // Last, so it's over the outlines.
        if (MoveHandle.Of(_whole, _placed, selected) is { } place)
        {
            MoveHandle.Draw(view.Debug, camera, place, _handle);
        }
    }

    /// <summary>
    /// Makes the world hold what the scene places: an entity for each, counting its place from its parent's as the
    /// game's own would, and under it a box for one that has a model.
    /// </summary>
    private void Build()
    {
        // Destroying a parent takes its children with it.
        foreach (var entity in _shown.Values.Where(world.IsAlive))
        {
            world.Destroy(entity);
        }

        _shown.Clear();
        _placed = session.Placed;
        _whole = session.Whole;
        foreach (var placed in _placed)
        {
            var entity = placed.Parent is { } parent
                ? world.Spawn(placed.Local, new Parent(_shown[parent]))
                : world.Spawn(placed.Local);
            _shown.Add(placed.Key, entity);
            if (SceneDrawing.IsSolid(_mode) && placed.Look is PlacedLook.Model or PlacedLook.Missing)
            {
                world.Spawn(PlacedEntity.StandIn, new Model(ModelRef.Cube, ColorOf(placed)), new Parent(entity));
            }
        }

        _revision = session.Revision;
        Builds++;
    }

    /// <summary>
    /// Puts what the session now shows elsewhere at its new place. Only what's counted from another place itself has to
    /// move, as the world counts everything under that from it. It's there at once: a glide between ticks would leave
    /// it behind its outline.
    /// </summary>
    private void Move()
    {
        foreach (var (was, now) in _placed.Zip(session.Placed))
        {
            if (now.Local != was.Local)
            {
                world.Teleport(_shown[now.Key], now.Local);
            }
        }

        _placed = session.Placed;
    }

    /// <summary>
    /// A stand-in's colour: the same for everything with the same model, so a row of pillars reads as one kind of
    /// thing.
    /// </summary>
    private static Vector3 ColorOf(PlacedEntity placed) => placed.Look == PlacedLook.Missing ? MissingColor : InkOf(placed).Linear;

    /// <summary>The colour a stand-in's edges have where they're all that's drawn of it, which is the stand-in's own.</summary>
    private static Color InkOf(PlacedEntity placed)
    {
        if (placed.Look == PlacedLook.Missing)
        {
            return MissingInk;
        }

        uint hash = (placed.Model ?? "").Aggregate(2166136261, (mixed, letter) => (mixed ^ letter) * 16777619);
        return Color.Oklch(0.74f, 0.045f, hash % 360u);
    }
}
