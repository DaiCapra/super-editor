using System.Numerics;
using Super;
using SuperEditor.Scenes;
using SuperEditor.Settings;

namespace SuperEditor.SceneView;

/// <summary>
/// The game inside the scene view: a world with the model of each thing the open scene places, or of each entity of the
/// running game while that shows, and a box that stands in for a model that isn't there. It's lit by the editor's own sun
/// and seen from the editor's own camera. It only shows what the <see cref="ISceneSource"/> of the moment holds, the way
/// the <see cref="EditorSettings"/> say and in the <see cref="DrawMode"/> the toolbar has picked, with the handle that a
/// <see cref="MoveDrag"/> changes the selected entities by. It builds its world again when the files were read again, a
/// model has arrived or it's of something else, and only moves what's in it while a place is tried or a game goes on.
/// </summary>
public sealed class SceneViewGame(
    World world,
    Content content,
    Graphics graphics,
    SceneSession session,
    SceneSources sources,
    EditorSettings settings,
    SceneDrawing drawing,
    MoveDrag move,
    SceneModels models,
    SceneModelFiles files) : IGame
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

    /// <summary>The edges of the box round a thing, which are dark so that they show over what's lit.</summary>
    private static readonly Color EdgeColor = new(0f, 0f, 0f, 0.7f);
    private static readonly DebugLook Edge = new(Thickness: 1.5f);

    private static readonly Color Selection = Color.Hex("#FF9D2E");
    private static readonly Color SelectionInside = Selection with { A = 0.45f };
    private static readonly Vector3 MissingColor = new(0.85f, 0.2f, 0.6f);
    private static readonly DebugLook Outline = new(Thickness: 2f, OnTop: true);

    /// <summary>The world's entity for each of <see cref="_placed"/>, by its key.</summary>
    private readonly Dictionary<string, Entity> _shown = new(StringComparer.Ordinal);

    /// <summary>What shows each model or box, by the key of the entity that has it.</summary>
    private readonly Dictionary<string, Entity> _solid = new(StringComparer.Ordinal);

    /// <summary>What the content has under each name, by the models' names.</summary>
    private readonly Dictionary<string, (SceneModel Model, ModelRef Ref)> _named = new(StringComparer.Ordinal);
    private readonly SceneRedraw _redraw = new();
    private Entity _light;
    private int _revision = -1;

    /// <summary>Which reading of the models the world was built with.</summary>
    private int _models = -1;

    /// <summary>The mode the picture is drawn in.</summary>
    private DrawMode _mode;

    /// <summary>What the picture is of.</summary>
    private ISceneSource _source = sources.Now;

    /// <summary>
    /// What the world holds, as it was taken from there. The outlines and the handle are drawn from it too, so
    /// they never run ahead of what they're round.
    /// </summary>
    private IReadOnlyList<PlacedEntity> _placed = [];
    private HandleLook _handle;
    private ShapesLook _shapes;

    /// <summary>The size of the picture in interface units, which what's the same size from any distance is sized against.</summary>
    private Vector2 _screen;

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
        world.Spawn(Sky);
        _light = world.Spawn(Sun, SunShadows());

        // The first frame is drawn before the first tick, so it can't wait for that.
        TakeOver();
    }

    public void Update(GameTime time) => TakeOver();

    /// <summary>Has the picture drawn again and settle, as it starts from nothing at another size.</summary>
    public void Resized()
    {
        _screen = move.Screen;
        _redraw.Restart();
    }

    /// <summary>Takes over what the picture is drawn from as the session, the drag and the settings have it now.</summary>
    private void TakeOver()
    {
        _mode = drawing.Mode;
        var source = sources.Now;
        if (!ReferenceEquals(_source, source) || _models != models.Revision || (_revision != source.Revision && sources.Live is null))
        {
            _source = source;
            Build();
        }
        else if (_revision != source.Revision)
        {
            Change();
        }
        else if (!ReferenceEquals(_placed, source.Placed))
        {
            Move();
        }

        _handle = move.Look;
        _shapes = move.Shapes.LookOf(_placed);
        _screen = move.Screen;
        world.Get<Shadows>(_light) = SunShadows();
        graphics.DebugView = SceneDrawing.ViewOf(_mode);

        // The effects someone can choose, which the next frame follows. What SceneViewport started the picture with
        // decides the rest. A mode without light has no use for what shades one thing by another.
        bool lit = SceneDrawing.IsLit(_mode);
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
        _source.Selected,
        _source.Selection,
        settings.ShowGrid,
        graphics.Shadowing.SunShadows,
        graphics.Shadowing.ContactShadows,
        graphics.Lighting.AmbientOcclusion,
        graphics.Screen.AntiAliasing,
        graphics.Screen.RenderScale,
        _mode,
        _models,
        _shapes);

    public void Draw(View view)
    {
        _redraw.Drew(Look);
        var camera = session.Camera.Current;
        view.Camera(in camera);
        if (settings.ShowGrid)
        {
            SceneGrid.Draw(view.Debug, session.Camera);
        }

        SceneIcons.Draw(view.Debug, camera, _screen, _placed, IconColor);
        foreach (var placed in _placed)
        {
            if (_mode == DrawMode.ShadedWireframe && placed.Look is PlacedLook.Model or PlacedLook.Missing && placed.Box is { } solid)
            {
                view.Debug.Box(solid, EdgeColor, Edge);
            }

            if (placed.Look == PlacedLook.Marker)
            {
                view.Debug.Axes(placed.World, PlacedEntity.MarkerSize);
            }

            if (placed.Look is not (PlacedLook.Icon or PlacedLook.None) && _source.IsWithinSelection(placed.Key) && placed.Box is { } box)
            {
                view.Debug.Box(box, IsSelected(placed) ? Selection : SelectionInside, Outline);
            }
        }

        CameraAim.Draw(view.Debug, _placed, one => _source.IsWithinSelection(one.Key));
        ShapeDrag.Draw(view.Debug, camera, _screen, _shapes);

        // Last, so it's over the outlines. An entity that's being turned is turned as the drag has it and not its files.
        if (_source.HandleIn(_placed) is { } place)
        {
            SceneHandle.Draw(view.Debug, camera, place with { Rotation = _handle.Rotation }, _handle);
        }
    }

    /// <summary>The colour that says an icon is of something selected, or under it, as an outline does for a box. Else it's null.</summary>
    private Color? IconColor(PlacedEntity placed) =>
        !_source.IsWithinSelection(placed.Key) ? null : IsSelected(placed) ? Selection : SelectionInside;

    /// <summary>Whether something is selected, by itself or as a part of what places it.</summary>
    private bool IsSelected(PlacedEntity placed) => _source.IsSelected(placed.Owner) || _source.IsSelected(placed.Key);

    /// <summary>
    /// Makes the world hold what there is to show: an entity for each, counting its place from its parent's as the
    /// game's own would, and under it what shows for it.
    /// </summary>
    private void Build()
    {
        foreach (string key in _shown.Keys.ToArray())
        {
            Remove(key);
        }

        _placed = _source.Placed;
        var wanted = Wanted();
        LetGoOfModels(wanted);
        TakeModels(wanted);
        foreach (var placed in _placed)
        {
            Spawn(placed);
        }

        _revision = _source.Revision;
        _models = models.Revision;
        Builds++;
    }

    /// <summary>
    /// Takes in what came to the running game and what went, and leaves the rest as it is. A game can have a new entity on
    /// every tick, such as a shot, which is no reason to make thousands of others again.
    /// </summary>
    private void Change()
    {
        var last = _placed.ToDictionary(placed => placed.Key, StringComparer.Ordinal);
        _placed = _source.Placed;
        TakeModels(Wanted());
        var kept = new HashSet<string>(StringComparer.Ordinal);
        foreach (var now in _placed)
        {
            // One whose parent is made again went with that, as the world takes away what's under an entity.
            if (last.Remove(now.Key, out var was) && was.Parent == now.Parent && (now.Parent is null || kept.Contains(now.Parent))
                && was.Model == now.Model && IsSolid(was) == IsSolid(now))
            {
                kept.Add(now.Key);
                Put(was, now);
            }
            else
            {
                Remove(now.Key);
                Spawn(now);
            }
        }

        foreach (string gone in last.Keys)
        {
            Remove(gone);
        }

        _revision = _source.Revision;
    }

    private static bool IsSolid(PlacedEntity placed) => placed.Look is PlacedLook.Model or PlacedLook.Missing;

    /// <summary>Puts an entity in the world. Its parent is there already.</summary>
    private void Spawn(PlacedEntity placed)
    {
        var entity = placed.Parent is { } parent
            ? world.Spawn(placed.Local, new Parent(_shown[parent]))
            : world.Spawn(placed.Local);
        _shown.Add(placed.Key, entity);
        if (IsSolid(placed))
        {
            var (place, model) = placed.Look == PlacedLook.Model && RefOf(placed.Model) is { } named
                ? (Transform.Identity, Dressed(named, placed.Dress))
                : (PlacedEntity.StandIn, new Model(ModelRef.Cube, ColorOf(placed)));
            _solid.Add(placed.Key, world.Spawn(place, model, new Parent(entity)));
        }
    }

    /// <summary>Takes an entity out of the world, and with it what's under it, some of which may be gone already.</summary>
    private void Remove(string key)
    {
        _solid.Remove(key);
        if (_shown.Remove(key, out var entity) && world.IsAlive(entity))
        {
            world.Destroy(entity);
        }
    }

    /// <summary>The models of what's placed, by their names, as far as they're there.</summary>
    private Dictionary<string, SceneModel> Wanted() => _placed.Select(placed => placed.Model).OfType<string>().Distinct(StringComparer.Ordinal)
        .Select(models.Of).OfType<SceneModel>().ToDictionary(model => model.Name, StringComparer.Ordinal);

    /// <summary>
    /// Lets go of the models that nothing is of any more and of those that another build has made another model of. Nothing
    /// in the world has one just then.
    /// </summary>
    private void LetGoOfModels(Dictionary<string, SceneModel> wanted)
    {
        foreach (var (model, named) in _named.Values.Where(named => wanted.GetValueOrDefault(named.Model.Name) != named.Model).ToArray())
        {
            content.Models.Unload(named);
            _named.Remove(model.Name);
        }
    }

    /// <summary>Has the content know each of these models by its name.</summary>
    private void TakeModels(Dictionary<string, SceneModel> wanted)
    {
        foreach (var model in wanted.Values.Where(model => !_named.ContainsKey(model.Name)))
        {
            files.Put(model);
            _named.Add(model.Name, (model, content.Model(model.Name)));
        }
    }

    /// <summary>What Super draws for the name of a model, or null while there's none to show.</summary>
    private ModelRef? RefOf(string? model) =>
        BuiltInShape.Named(model)?.Model ?? (model is not null && _named.TryGetValue(model, out var named) ? named.Ref : null);

    /// <summary>A model with what its entity changes about it. Meshes it doesn't have are the game's to complain about, and it shows whole.</summary>
    private Model Dressed(ModelRef model, ModelDress dress)
    {
        MeshMask? shown = null;
        if (dress.Meshes.Count > 0 && !model.IsBuiltIn)
        {
            try
            {
                shown = content.Models.Meshes(model, [.. dress.Meshes]);
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
            }
        }

        return new Model(model, dress.Color, shown, Opacity: dress.Opacity);
    }

    /// <summary>Puts everything that now shows elsewhere or in another way there and that way, with nothing new or gone.</summary>
    private void Move()
    {
        foreach (var (was, now) in _placed.Zip(_source.Placed))
        {
            if (!ReferenceEquals(was, now))
            {
                Put(was, now);
            }
        }

        _placed = _source.Placed;
    }

    /// <summary>
    /// Puts an entity at its new place and gives its model its new look. Only what's counted from another place itself has to
    /// move, as the world counts everything under that from it. It's there at once: a glide between ticks would leave
    /// it behind its outline.
    /// </summary>
    private void Put(PlacedEntity was, PlacedEntity now)
    {
        if (now.Local != was.Local)
        {
            world.Teleport(_shown[now.Key], now.Local);
        }

        if (now.Dress != was.Dress && now.Look == PlacedLook.Model && RefOf(now.Model) is { } named)
        {
            world.Get<Model>(_solid[now.Key]) = Dressed(named, now.Dress);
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

        uint hash = (placed.Model ?? "").Aggregate(2166136261, (mixed, letter) => (mixed ^ letter) * 16777619);
        return Color.Oklch(0.74f, 0.045f, hash % 360u).Linear;
    }
}
