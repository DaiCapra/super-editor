using System.Numerics;
using Super;
using SuperEditor.Scenes;
using SuperEditor.Settings;

namespace SuperEditor.SceneView;

/// <summary>
/// The game inside the scene view: a world with a stand-in for each thing the open scene places, lit by the editor's
/// own sun and seen from the editor's own camera. It only shows what the <see cref="SceneSession"/> holds, the way the
/// <see cref="EditorSettings"/> say, with the handle that a <see cref="MoveDrag"/> moves the selected entity by. It
/// builds its world again when the session has read the files again, and only moves what's in it while a place is tried.
/// </summary>
public sealed class SceneViewGame(World world, Graphics graphics, SceneSession session, EditorSettings settings, MoveDrag move) : IGame
{
    /// <summary>How far round the camera the sharpest of the sun's shadows reach, against how far away its pivot is.</summary>
    private const float ShadowReach = 0.75f;

    /// <summary>A sun narrow enough for a shadow to show where a thing's edge is.</summary>
    private const float SunSize = 0.03f;

    private static readonly Color Selection = Color.Hex("#FF9D2E");
    private static readonly Color SelectionInside = Selection with { A = 0.45f };
    private static readonly Vector3 MissingColor = new(0.85f, 0.2f, 0.6f);
    private static readonly DebugLook Outline = new(Thickness: 2f, OnTop: true);

    /// <summary>The world's entity for each of <see cref="_placed"/>, in the same order.</summary>
    private readonly List<Entity> _shown = [];
    private readonly SceneRedraw _redraw = new();
    private Entity _light;
    private int _revision = -1;

    /// <summary>
    /// What the world holds, as it was taken from the session. The outlines and the handle are drawn from it too, so
    /// they never run ahead of what they're round.
    /// </summary>
    private IReadOnlyList<PlacedEntity> _placed = [];
    private Scenes.Scene? _scene;
    private HandleLook? _handle;

    /// <summary>How many times anything was taken over that the picture is drawn from, for <see cref="SceneLook.Builds"/>.</summary>
    private int _taken;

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
        // An even grey sky: it's what lights the sides the sun doesn't reach, and what shows behind the scene.
        world.Spawn(new Sky(new SkySettings
        {
            Zenith = new Vector3(0.15f, 0.16f, 0.19f),
            Horizon = new Vector3(0.27f, 0.28f, 0.3f),
            Ground = new Vector3(0.13f, 0.13f, 0.14f),
        }));
        _light = world.Spawn(new Sun(new Vector3(-0.5f, 1.3f, 0.8f), new Vector3(2.6f)), SunShadows());
        Build();

        // The first frame is drawn before the first tick, so it can't wait for that.
        TakeHandle();
        SetEffects();
    }

    public void Update(GameTime time)
    {
        if (_revision != session.Revision)
        {
            Build();
        }
        else if (!ReferenceEquals(_placed, session.Placed))
        {
            Move();
        }

        TakeHandle();
        world.Get<Shadows>(_light) = SunShadows();
        SetEffects();
    }

    /// <summary>
    /// Turns the effects someone can choose on or off as the settings have them, which the next frame follows. What
    /// <see cref="SceneViewport"/> started the picture with decides the rest.
    /// </summary>
    private void SetEffects()
    {
        graphics.Shadowing.SunShadows = settings.SunShadows;
        graphics.Shadowing.ContactShadows = settings.ContactShadows;
        graphics.Lighting.AmbientOcclusion = settings.AmbientOcclusion;

        // The history only smooths the occlusion's grain, so it has nothing to do without it.
        graphics.Lighting.OcclusionHistory = settings.AmbientOcclusion;
        graphics.Screen.AntiAliasing = settings.AntiAliasing;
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
        _taken,
        session.Selected,
        settings.ShowGrid,
        graphics.Shadowing.SunShadows,
        graphics.Shadowing.ContactShadows,
        graphics.Lighting.AmbientOcclusion,
        graphics.Screen.AntiAliasing);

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
        foreach (var placed in _placed)
        {
            if (placed.Look == PlacedLook.Marker)
            {
                view.Debug.Axes(placed.World, PlacedEntity.MarkerSize);
            }

            if (selected is null || placed.Box is not { } box)
            {
                continue;
            }

            if (placed.Owner == selected)
            {
                view.Debug.Box(box, Selection, Outline);
            }
            else if (ScenePath.IsUnder(placed.Owner, selected))
            {
                view.Debug.Box(box, SelectionInside, Outline);
            }
        }

        // Last, so it's over the outlines.
        if (_handle is { } look && MoveHandle.Of(_scene, _placed, selected) is { } place)
        {
            MoveHandle.Draw(view.Debug, camera, place, look);
        }
    }

    /// <summary>
    /// Makes the world hold what the scene places: an entity for each, counting its place from its parent's as the
    /// game's own would, and under it a box for one that has a model.
    /// </summary>
    private void Build()
    {
        foreach (var entity in _shown)
        {
            // Destroying a parent takes its children with it.
            if (world.IsAlive(entity))
            {
                world.Destroy(entity);
            }
        }

        _shown.Clear();
        _placed = session.Placed;
        _scene = session.Scene;
        var byKey = new Dictionary<string, Entity>(_placed.Count, StringComparer.Ordinal);
        foreach (var placed in _placed)
        {
            var entity = placed.Parent is { } parent
                ? world.Spawn(placed.Local, new Parent(byKey[parent]))
                : world.Spawn(placed.Local);
            byKey[placed.Key] = entity;
            _shown.Add(entity);
            if (placed.Look is PlacedLook.Model or PlacedLook.Missing)
            {
                world.Spawn(PlacedEntity.StandIn, new Model(ModelRef.Cube, ColorOf(placed)), new Parent(entity));
            }
        }

        _revision = session.Revision;
        Builds++;
        _taken++;
    }

    /// <summary>
    /// Puts what the session now shows elsewhere at its new place. Only what's counted from another place itself has to
    /// move, as the world counts everything under that from it. It's there at once: a glide between ticks would leave
    /// it behind its outline.
    /// </summary>
    private void Move()
    {
        var placed = session.Placed;
        for (int i = 0; i < placed.Count; i++)
        {
            if (!ReferenceEquals(placed[i], _placed[i]) && placed[i].Local != _placed[i].Local)
            {
                world.Teleport(_shown[i], placed[i].Local);
            }
        }

        _placed = placed;
        _taken++;
    }

    /// <summary>Takes over how the handle shows, such as which arrow the mouse is on.</summary>
    private void TakeHandle()
    {
        if (_handle != move.Look)
        {
            _handle = move.Look;
            _taken++;
        }
    }

    /// <summary>
    /// A stand-in's colour: the same for everything with the same model, so a row of pillars reads as one kind of
    /// thing.
    /// </summary>
    private static Vector3 ColorOf(PlacedEntity placed)
    {
        if (placed.Look == PlacedLook.Missing)
        {
            return MissingColor;
        }

        uint hash = 2166136261;
        foreach (char letter in placed.Model ?? string.Empty)
        {
            hash = (hash ^ letter) * 16777619;
        }

        return Color.Oklch(0.74f, 0.045f, hash % 360u).Linear;
    }
}
