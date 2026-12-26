using System.Numerics;
using Microsoft.Extensions.DependencyInjection;
using Super;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Play;
using SuperEditor.Settings;

namespace SuperEditor.SceneView;

/// <summary>
/// The scene view's picture, kept at the size of its place in the window. The picture is an inner game's, which can't be
/// given a new size, so a new one is started once the window has stopped changing size, and the old one is stretched
/// until then. An inner game gets no input of its own either, so <see cref="SceneControls"/> reads the mouse and keys
/// out here and moves the camera the inner game draws from.
/// </summary>
/// <param name="commands">What changes the scene's files when something in the view is moved.</param>
/// <param name="panels">Which of the window's parts show, as the view gets the room of one that doesn't.</param>
/// <param name="drawing">How the view draws as it starts. Without one it's shaded.</param>
/// <param name="play">The project's game, whose last build has the models. Without one only the built-in shapes show, and boxes for the rest.</param>
public sealed class SceneViewport(
    InnerGames inner,
    Input input,
    GameDisplay display,
    SceneSession session,
    EditorSettings settings,
    ICommandRunner commands,
    EditorPanels panels,
    SceneDrawing? drawing = null,
    GamePlay? play = null)
{
    /// <summary>How many ticks the view keeps a new size before the picture is made again at it.</summary>
    public const int SettleTicks = 12;

    /// <summary>The narrowest and widest angles a camera still shows a scene with, in degrees.</summary>
    private const float NarrowestView = 10f;
    private const float WidestView = 120f;

    private readonly SceneControls _controls = new(input, session, settings, commands);
    private InnerGame<SceneViewGame>? _game;
    private (int Width, int Height) _wanted;
    private int _settled;

    /// <summary>What the view does and shows as someone set it, which may change at any time.</summary>
    public EditorSettings Settings => settings;

    /// <summary>How the view draws, which may change at any time.</summary>
    public SceneDrawing Drawing { get; } = drawing ?? new SceneDrawing();

    /// <summary>The models of the open scene, for a test to look at.</summary>
    public SceneModels Models { get; } = new(session, play);

    /// <summary>Where the view is in the window, in interface units.</summary>
    public UiRect Pane { get; private set; }

    /// <summary>The picture to show, or null until the view has a size.</summary>
    public GameImage? Image => _game?.Image;

    /// <summary>How many pictures have been started. It rises when <see cref="Image"/> becomes another one.</summary>
    public int Pictures { get; private set; }

    /// <summary>
    /// The box being dragged over the view to select what's in it, as two of its corners in interface units from the
    /// view's corner, or null while none is.
    /// </summary>
    public (Vector2 From, Vector2 To)? Box => _controls.Box;

    /// <summary>The game inside the view, or null until the view has a size.</summary>
    public SceneViewGame? Game => _game?.Game;

    /// <summary>
    /// Whether an arrow of the move handle was held or a box was dragged at any time during the last <see cref="Update"/>,
    /// also when that let go of it. The keys of such a tick are the drag's, so the Escape that gives it up needn't also let the selection go.
    /// </summary>
    public bool Dragging { get; private set; }

    /// <summary>
    /// Whether the picture has to be drawn again to be right. While it's false the picture rests: it keeps what it
    /// shows and costs the GPU nothing.
    /// </summary>
    public bool WantsFrame => Game is { WantsFrame: true };

    /// <summary>
    /// Keeps the view's place, picture and camera as the window and the settings have them, and lets the picture rest
    /// while nothing in it changes. Without <paramref name="steer"/> it leaves the mouse and keys alone, for while they
    /// belong to something over the view, and lets go of what they were doing.
    /// </summary>
    public void Update(GameTime time, bool steer = true)
    {
        float scale = display.UiScale * display.PixelsPerPoint;
        var screen = input.ScreenSize / scale;
        Pane = EditorLayout.SceneView(screen.X, screen.Y, panels.BottomOpen);

        // Kept to what a camera can show. One that isn't a number leaves the camera's as it is.
        if (!float.IsNaN(Settings.FieldOfView))
        {
            session.Camera.FieldOfView = float.DegreesToRadians(Math.Clamp(Settings.FieldOfView, NarrowestView, WidestView));
        }

        // Only a window someone sees has a size. In a screenshot everything is there from the first frame.
        Models.Update(wait: display.Size is null);
        Fit(scale, time.Scaled(SettleTicks));

        Dragging = _controls.Dragging;
        if (steer)
        {
            _controls.Steer(time, Pane, scale);
        }
        else
        {
            _controls.LetGo();
        }

        Dragging |= _controls.Dragging;

        // Last, so what the mouse and keys just did shows in this tick's frame.
        if (_game is { } game)
        {
            game.Hidden = !WantsFrame;
        }
    }

    /// <summary>Starts the picture at the view's size in pixels, and again once the view has kept another size for a while.</summary>
    private void Fit(float scale, int settleTicks)
    {
        (int Width, int Height) size = ((int)MathF.Round(Pane.Width * scale), (int)MathF.Round(Pane.Height * scale));

        // A minimized window has no room for the view. The picture it had is right again when it comes back.
        if (size.Width < 1 || size.Height < 1 || (_game is { } game && (game.Image.Width, game.Image.Height) == size))
        {
            _settled = 0;
            return;
        }

        _settled = size == _wanted ? _settled + 1 : 0;
        _wanted = size;
        if (_game is not null && _settled < settleTicks)
        {
            return;
        }

        var old = _game;
        _controls.Handle.Screen = new Vector2(Pane.Width, Pane.Height);
        _game = inner.Start<SceneViewGame>(
            new InnerGameOptions(size.Width, size.Height) { Graphics = ViewGraphics() },
            services =>
            {
                var files = new SceneModelFiles();
                services.AddSingleton(session).AddSingleton(Settings).AddSingleton(Drawing).AddSingleton(_controls.Handle)
                    .AddSingleton(Models).AddSingleton(files).AddContentFiles(files);
            });
        Pictures++;
        _settled = 0;
        old?.Dispose();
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
