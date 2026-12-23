using System.Numerics;
using Microsoft.Extensions.DependencyInjection;
using Super;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Settings;

namespace SuperEditor.SceneView;

/// <summary>
/// The scene view's picture, kept at the size of its place in the window. The picture is an inner game's, which can't be
/// given a new size, so a new one is started once the window has stopped changing size, and the old one is stretched
/// until then. An inner game gets no input of its own either, so <see cref="SceneControls"/> reads the mouse and keys
/// out here and moves the camera the inner game draws from.
/// </summary>
public sealed class SceneViewport
{
    /// <summary>How many ticks the view keeps a new size before the picture is made again at it.</summary>
    public const int SettleTicks = 12;

    /// <summary>The narrowest and widest angles a camera still shows a scene with, in degrees.</summary>
    private const float NarrowestView = 10f;
    private const float WidestView = 120f;

    private readonly InnerGames _inner;
    private readonly Input _input;
    private readonly GameDisplay _display;
    private readonly SceneSession _session;
    private readonly EditorPanels? _panels;
    private readonly MoveDrag _move;
    private readonly SceneControls _controls;
    private InnerGame<SceneViewGame>? _game;
    private (int Width, int Height) _wanted;
    private int _settled;

    /// <param name="commands">What changes the scene's files when something in the view is moved. Without one nothing can be.</param>
    /// <param name="panels">Which of the window's parts show, as the view gets the room of one that doesn't.</param>
    public SceneViewport(
        InnerGames inner,
        Input input,
        GameDisplay display,
        SceneSession session,
        EditorSettings? settings = null,
        ICommandRunner? commands = null,
        EditorPanels? panels = null)
    {
        _inner = inner;
        _input = input;
        _display = display;
        _session = session;
        _panels = panels;
        Settings = settings ?? new EditorSettings();
        _move = new MoveDrag(session, commands);
        _controls = new SceneControls(input, session, Settings, _move);
    }

    /// <summary>What the view does and shows as someone set it, which may change at any time.</summary>
    public EditorSettings Settings { get; }

    /// <summary>Where the view is in the window, in interface units.</summary>
    public UiRect Pane { get; private set; }

    /// <summary>The picture to show, or null until the view has a size.</summary>
    public GameImage? Image => _game?.Image;

    /// <summary>How many pictures have been started. It rises when <see cref="Image"/> becomes another one.</summary>
    public int Pictures { get; private set; }

    /// <summary>The game inside the view, or null until the view has a size.</summary>
    public SceneViewGame? Game => _game?.Game;

    /// <summary>
    /// Whether an arrow of the move handle was held at any time during the last <see cref="Update"/>, also when that let
    /// go of it. The keys of such a tick are the drag's, so the Escape that gives it up needn't also let the selection go.
    /// </summary>
    public bool Moving { get; private set; }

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
        float scale = _display.UiScale * _display.PixelsPerPoint;
        var screen = _input.ScreenSize / scale;
        Pane = EditorLayout.SceneView(screen.X, screen.Y, _panels is { LogOpen: true });
        _session.Camera.FieldOfView = Angle(Settings.FieldOfView, _session.Camera.FieldOfView);
        Fit(scale);

        Moving = _move.Holds;
        if (steer)
        {
            _controls.Steer(time, Pane, scale);
        }
        else
        {
            _controls.LetGo();
        }

        Moving |= _move.Holds;

        // Last, so what the mouse and keys just did shows in this tick's frame.
        if (_game is { } game)
        {
            game.Hidden = !WantsFrame;
        }
    }

    /// <summary>
    /// The camera's angle in radians for one set in degrees, kept to what a camera can show, or
    /// <paramref name="current"/> for one that isn't a number.
    /// </summary>
    private static float Angle(float degrees, float current) =>
        float.IsNaN(degrees) ? current : float.DegreesToRadians(Math.Clamp(degrees, NarrowestView, WidestView));

    /// <summary>Starts the picture at the view's size in pixels, and again once the view has kept another size for a while.</summary>
    private void Fit(float scale)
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
        if (_game is not null && _settled < SettleTicks)
        {
            return;
        }

        var old = _game;
        _move.Screen = new Vector2(Pane.Width, Pane.Height);
        _game = _inner.Start<SceneViewGame>(
            new InnerGameOptions(size.Width, size.Height) { Graphics = ViewGraphics() },
            services => services.AddSingleton(_session).AddSingleton(Settings).AddSingleton(_move));
        Pictures++;
        _settled = 0;
        old?.Dispose();
    }

    /// <summary>
    /// How the view is drawn whatever the settings say: shapes in full detail, with none of what a game adds for mood,
    /// which would get between the scene and whoever is placing things in it. <see cref="SceneViewGame"/> turns on the
    /// shadows and shading that someone can choose.
    /// </summary>
    private static Graphics ViewGraphics()
    {
        var graphics = Graphics.Fastest();
        graphics.Drawing.MeshDetail = 1f;
        return graphics;
    }
}
