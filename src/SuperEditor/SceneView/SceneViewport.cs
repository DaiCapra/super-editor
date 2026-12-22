using System.Numerics;
using Microsoft.Extensions.DependencyInjection;
using Super;
using Super.Ui;
using SuperEditor.Scenes;
using SuperEditor.Settings;

namespace SuperEditor.SceneView;

/// <summary>
/// The scene view's picture, and the mouse and keys over it. The picture is an inner game's, which can't be given a
/// new size, so a new one is started once the window has stopped changing size, and the old one is stretched until
/// then. An inner game gets no input of its own either, so the editor reads the mouse here and moves the camera the
/// inner game draws from. The settings are read every tick, so a change to them shows without anyone passing it on.
/// </summary>
public sealed class SceneViewport(InnerGames inner, Input input, GameDisplay display, SceneSession session, EditorSettings? settings = null)
{
    /// <summary>How many ticks the view keeps a new size before the picture is made again at it.</summary>
    public const int SettleTicks = 12;

    /// <summary>How far the mouse may move between press and release and still be a click, in pixels.</summary>
    private const float ClickSlack = 4f;

    /// <summary>The slowest the camera flies, in units a second, however near its pivot is.</summary>
    private const float SlowestFlight = 2f;

    /// <summary>The narrowest and widest angles a camera still shows a scene with, in degrees.</summary>
    private const float NarrowestView = 10f;
    private const float WidestView = 120f;

    private InnerGame<SceneViewGame>? _game;
    private (int Width, int Height) _wanted;
    private int _settled;
    private Drag _drag;
    private bool _dragStarted;
    private Vector2 _pressedAt;

    private enum Drag
    {
        None,

        /// <summary>The left button, which picks when it's let go where it went down.</summary>
        Click,

        /// <summary>
        /// The right button, which turns the camera: round its pivot, or on the spot as a person's head turns while
        /// Alt is held.
        /// </summary>
        Turn,

        /// <summary>The middle button, which slides the camera sideways.</summary>
        Pan,
    }

    /// <summary>What the view does and shows as someone set it, which may change at any time.</summary>
    public EditorSettings Settings { get; } = settings ?? new EditorSettings();

    /// <summary>Where the view is in the window, in interface units.</summary>
    public UiRect Pane { get; private set; }

    /// <summary>The picture to show, or null until the view has a size.</summary>
    public GameImage? Image => _game?.Image;

    /// <summary>How many pictures have been started. It rises when <see cref="Image"/> becomes another one.</summary>
    public int Pictures { get; private set; }

    /// <summary>The game inside the view, or null until the view has a size.</summary>
    public SceneViewGame? Game => _game?.Game;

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
        Pane = EditorLayout.SceneView(screen.X, screen.Y);
        session.Camera.FieldOfView = Angle(Settings.FieldOfView, session.Camera.FieldOfView);
        Fit(scale);
        if (steer)
        {
            Steer(time, scale);
        }
        else
        {
            LetGo();
        }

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
        float.IsNaN(degrees) ? current : Math.Clamp(degrees, NarrowestView, WidestView) * MathF.PI / 180f;

    /// <summary>How many times the usual speed something goes, which is the usual for one that isn't a positive number.</summary>
    private static float Times(float speed) => float.IsFinite(speed) && speed > 0f ? speed : 1f;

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
        _game = inner.Start<SceneViewGame>(
            new InnerGameOptions(size.Width, size.Height) { Graphics = ViewGraphics() },
            services => services.AddSingleton(session).AddSingleton(Settings));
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

    /// <summary>Ends what the mouse was doing with nothing picked, and gives back a mouse held for turning.</summary>
    private void LetGo()
    {
        if (_drag == Drag.Turn)
        {
            input.Mouse.Locked = false;
        }

        _drag = Drag.None;
    }

    private void Steer(GameTime time, float scale)
    {
        var mouse = input.Mouse;
        var camera = session.Camera;
        var at = mouse.Position / scale;

        // A press or a turn of the wheel on the interface, such as on a menu open over the view, never gets here: Super
        // keeps those from the game.
        bool over = Pane.Contains(at.X, at.Y);
        if (_drag == Drag.None && over)
        {
            Begin(mouse.Position);
        }

        // The tick a button goes down, the mouse has only moved on its way there, which is no part of the drag. That
        // tick is also when a mouse that has just been locked reports a jump from wherever it was.
        var moved = _dragStarted ? Vector2.Zero : mouse.Delta;
        var turned = moved * Times(Settings.TurnSpeed);
        switch (_drag)
        {
            case Drag.Turn when input.Down(MouseButton.Right):
                // The mouse is held for as long as the button is, so a long turn doesn't stop at the screen's edge.
                // Alt is looked at every tick, so it can be pressed and let go in the middle of a turn.
                mouse.Locked = true;
                if (input.Down(Key.LeftAlt) || input.Down(Key.RightAlt))
                {
                    camera.Look(Settings.InvertLook ? turned with { Y = -turned.Y } : turned);
                }
                else
                {
                    camera.Orbit(turned);
                }

                Fly(time);
                break;
            case Drag.Turn:
                mouse.Locked = false;
                _drag = Drag.None;
                break;
            case Drag.Pan when input.Down(MouseButton.Middle):
                camera.Pan(moved, Pane.Height * scale);
                break;
            case Drag.Click when input.Down(MouseButton.Left):
                break;
            case Drag.Click:
                if (Vector2.Distance(mouse.Position, _pressedAt) <= ClickSlack * scale)
                {
                    Pick(at);
                }

                _drag = Drag.None;
                break;
            default:
                _drag = Drag.None;
                break;
        }

        _dragStarted = false;
        if (over && mouse.Scroll != 0f && _drag is Drag.None or Drag.Click)
        {
            camera.Zoom(mouse.Scroll * Times(Settings.ZoomSpeed));
        }

        if (input.Pressed(Key.F))
        {
            session.FrameSelection();
        }
    }

    /// <summary>Starts what a button that went down over the view does.</summary>
    private void Begin(Vector2 position)
    {
        if (input.Pressed(MouseButton.Right))
        {
            _drag = Drag.Turn;
        }
        else if (input.Pressed(MouseButton.Middle))
        {
            _drag = Drag.Pan;
        }
        else if (input.Pressed(MouseButton.Left))
        {
            _drag = Drag.Click;
            _pressedAt = position;
        }

        _dragStarted = _drag != Drag.None;
    }

    /// <summary>
    /// Flies with W, A, S and D, and Q and E for down and up, faster the further away the pivot is. The pivot flies
    /// along, so it works the same whichever way the camera is turning.
    /// </summary>
    private void Fly(GameTime time)
    {
        var move = new Vector3(Held(Key.D) - Held(Key.A), Held(Key.E) - Held(Key.Q), Held(Key.W) - Held(Key.S));
        if (move == Vector3.Zero)
        {
            return;
        }

        float speed = MathF.Max(session.Camera.Distance, SlowestFlight) * Times(Settings.FlySpeed);
        if (input.Down(Key.LeftShift) || input.Down(Key.RightShift))
        {
            speed *= Times(Settings.FastFlight);
        }

        session.Camera.Fly(Vector3.Normalize(move) * speed * time.TickSeconds);
    }

    private float Held(Key key) => input.Down(key) ? 1f : 0f;

    /// <summary>Selects what's under a point of the window, in interface units, or nothing when nothing is.</summary>
    private void Pick(Vector2 at)
    {
        if (_game is not { } game || Pane.Width <= 0f || Pane.Height <= 0f)
        {
            return;
        }

        // The picture may be stretched while the window changes size, so the point is counted across the view and
        // then across the picture, whose shape the camera was drawn for.
        var picture = new Vector2(game.Image.Width, game.Image.Height);
        var across = new Vector2((at.X - Pane.X) / Pane.Width, (at.Y - Pane.Y) / Pane.Height);
        var ray = session.Camera.Current.Ray(across * picture, picture);
        session.Select(ScenePlacement.Pick(session.Placed, ray), reveal: true);
    }
}
