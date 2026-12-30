using System.Numerics;
using Microsoft.Extensions.DependencyInjection;
using Super;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Docking;
using SuperEditor.Play;
using SuperEditor.Records;
using SuperEditor.Scenes;
using SuperEditor.Settings;

namespace SuperEditor.SceneView;

/// <summary>
/// The scene view's picture, kept at the size of its place in the window. The picture is an inner game's, which is given
/// each new size on the tick it comes, also while someone drags an edge, so it's never stretched.
/// An inner game gets no input of its own, so <see cref="SceneControls"/> reads the mouse and keys
/// out here and moves the camera the inner game draws from.
/// </summary>
/// <param name="commands">What changes the scene's files when something in the view is moved.</param>
/// <param name="panels">Where the window's parts are, the view among them.</param>
/// <param name="drawing">How the view draws as it starts. Without one it's shaded.</param>
/// <param name="play">The project's game, whose last build has the models. Without one only the built-in shapes show, and boxes for the rest.</param>
/// <param name="change">Changes the settings in a way that's kept, for the fly speed that the wheel sets.</param>
/// <param name="records">What has the project's schemas, for the shapes a game gives its own components. Without one, it reads them for itself.</param>
/// <param name="sources">What the view is of, which can be the running game. Without it, it's always the open scene.</param>
public sealed class SceneViewport(
    InnerGames inner,
    Input input,
    GameDisplay display,
    SceneSession session,
    EditorSettings settings,
    ICommandRunner commands,
    EditorPanels panels,
    SceneDrawing? drawing = null,
    GamePlay? play = null,
    Action<Action<EditorSettings>>? change = null,
    RecordFolder? records = null,
    SceneSources? sources = null)
{
    /// <summary>The narrowest and widest angles a camera still shows a scene with, in degrees.</summary>
    private const float NarrowestView = 10f;
    private const float WidestView = 120f;

    /// <summary>How far away something goes that's put where the picture shows nothing, not even the ground.</summary>
    private const float InTheAir = 8f;

    /// <summary>How many ticks pass between looks at the schema of the scenes for a change.</summary>
    private const int SchemaEvery = 60;

    private readonly SceneControls _controls = new(
        input, session, sources ??= new SceneSources(session, commands), settings, commands, drawing ??= new SceneDrawing(), change,
        records ?? (session.Folder is { } folder ? new RecordFolder(ProjectFolder.Of(folder)) : null));
    private bool _readSchema;
    private InnerGame<SceneViewGame>? _game;

    /// <summary>What the view does and shows as someone set it, which may change at any time.</summary>
    public EditorSettings Settings => settings;

    /// <summary>The handle on the selected entity, for a test to look at.</summary>
    public MoveDrag Handle => _controls.Handle;

    /// <summary>How the view draws and which handle it has, which may change at any time.</summary>
    public SceneDrawing Drawing { get; } = drawing!;

    /// <summary>What the view is of: the open scene, or the running game while that shows.</summary>
    public SceneSources Sources { get; } = sources!;

    /// <summary>The models of what's in view, for a test to look at.</summary>
    public SceneModels Models { get; } = new(session, play, sources!.Game);

    /// <summary>Where the view is in the window, in interface units.</summary>
    public UiRect Pane { get; private set; }

    /// <summary>The picture to show, or null until the view has a size.</summary>
    public GameImage? Image => _game?.Image;

    /// <summary>How many sizes the picture has been given. It rises when <see cref="Image"/> becomes another one.</summary>
    public int Pictures { get; private set; }

    /// <summary>
    /// The box being dragged over the view to select what's in it, as two of its corners in interface units from the
    /// view's corner, or null while none is.
    /// </summary>
    public (Vector2 From, Vector2 To)? Box => _controls.Box;

    /// <summary>The fly speed as it reads, for a moment after the wheel has changed it, and else null.</summary>
    public string? FlySpeedShown => _controls.FlySpeedShown;

    /// <summary>The game inside the view, or null until the view has a size.</summary>
    public SceneViewGame? Game => _game?.Game;

    /// <summary>
    /// Whether a part of the handle was held or a box was dragged at any time during the last <see cref="Update"/>,
    /// also when that let go of it. The keys of such a tick are the drag's, so the Escape that gives it up needn't also let the selection go.
    /// </summary>
    public bool Dragging { get; private set; }

    /// <summary>
    /// Whether the picture has to be drawn again to be right. While it's false the picture rests: it keeps what it
    /// shows and costs the GPU nothing.
    /// </summary>
    public bool WantsFrame => Game is { WantsFrame: true };

    /// <summary>
    /// The point of the scene that the mouse is over: on the model that's there, or else on the ground at height zero. Null
    /// while there's no picture.
    /// </summary>
    public Vector3? PointUnderMouse()
    {
        var screen = _controls.Handle.Screen;
        if (screen == Vector2.Zero || Pane is not { Width: > 0f, Height: > 0f })
        {
            return null;
        }

        var at = input.Mouse.Position / (display.UiScale * display.PixelsPerPoint) - new Vector2(Pane.X, Pane.Y);
        var ray = session.Camera.Current.Ray(at * screen / new Vector2(Pane.Width, Pane.Height), screen);
        if (ScenePlacement.Touched([.. session.Placed.Where(placed => placed.Look != PlacedLook.Icon)], ray) is { } touched)
        {
            return touched;
        }

        // Near the horizon the ground is so far away that nobody means it.
        float down = ray.Direction.Y < 0f ? -ray.Origin.Y / ray.Direction.Y : -1f;
        return ray.Origin + ray.Direction * (down is > 0f and < 500f ? down : InTheAir);
    }

    /// <summary>
    /// Keeps the view's place, picture and camera as the window and the settings have them, and lets the picture rest
    /// while nothing in it changes. Without <paramref name="steer"/> it leaves the mouse and keys alone, for while they
    /// belong to something over the view, and lets go of what they were doing.
    /// </summary>
    /// <param name="shown">Whether the view shows. While it doesn't, its picture isn't drawn.</param>
    /// <param name="keys">Whether the keys are the view's too, and not only the mouse.</param>
    public void Update(GameTime time, bool steer = true, bool shown = true, bool keys = true)
    {
        float scale = display.UiScale * display.PixelsPerPoint;
        var screen = input.ScreenSize / scale;
        panels.Room = EditorLayout.Room(screen.X, screen.Y);
        Pane = panels.InsideOf(EditorPanel.Scene) is { } inside ? SceneTabs.Under(inside, session) : Pane;

        // Kept to what a camera can show. One that isn't a number leaves the camera's as it is.
        if (!float.IsNaN(Settings.FieldOfView))
        {
            session.Camera.FieldOfView = float.DegreesToRadians(Math.Clamp(Settings.FieldOfView, NarrowestView, WidestView));
        }

        if (!_readSchema || time.IsEvery(SchemaEvery))
        {
            _readSchema = true;
            _controls.Handle.Shapes.Refresh();
        }

        // Only a window someone sees has a size. In a screenshot everything is there from the first frame.
        Models.Update(wait: display.Size is null);
        Fit(scale);

        Dragging = _controls.Dragging;
        if (steer)
        {
            _controls.Steer(time, Pane, scale, keys);
        }
        else
        {
            _controls.LetGo();
        }

        Dragging |= _controls.Dragging;

        // Last, so what the mouse and keys just did shows in this tick's frame.
        if (_game is { } game)
        {
            game.Hidden = !shown || !WantsFrame;
        }
    }

    /// <summary>Starts the picture at the view's size in pixels, and gives it each other size the view gets.</summary>
    private void Fit(float scale)
    {
        (int Width, int Height) size = ((int)MathF.Round(Pane.Width * scale), (int)MathF.Round(Pane.Height * scale));

        // A minimized window has no room for the view. The picture it had is right again when it comes back.
        if (size.Width < 1 || size.Height < 1 || (_game is { } game && (game.Image.Width, game.Image.Height) == size))
        {
            return;
        }

        Pictures++;
        _controls.Handle.Screen = new Vector2(Pane.Width, Pane.Height);
        if (_game is { } started)
        {
            started.Resize(size.Width, size.Height);
            started.Game.Resized();
            return;
        }

        _game = inner.Start<SceneViewGame>(
            new InnerGameOptions(size.Width, size.Height) { Graphics = ViewGraphics() },
            services =>
            {
                var files = new SceneModelFiles();
                services.AddSingleton(session).AddSingleton(Sources).AddSingleton(Settings).AddSingleton(Drawing).AddSingleton(_controls.Handle)
                    .AddSingleton(Models).AddSingleton(files).AddContentFiles(files);
            });
    }

    /// <summary>
    /// How the view is drawn whatever the settings say: shapes in full detail, with none of what a game adds for mood,
    /// which would get between the scene and whoever is placing things in it. <see cref="SceneViewGame"/> turns on the
    /// shadows and shading that someone can choose.
    /// </summary>
    internal static Graphics ViewGraphics()
    {
        var graphics = Graphics.Fastest();
        graphics.Drawing.MeshDetail = 1f;
        return graphics;
    }
}
