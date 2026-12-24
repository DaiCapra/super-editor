using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Scenes;
using SuperEditor.Settings;

namespace SuperEditor.SceneView;

/// <summary>
/// What the mouse and keys do over the scene view: they move its camera, pick what's clicked and drag the selected
/// entity by its handle. The settings are read every tick, so a change to them shows without anyone passing it on.
/// </summary>
/// <param name="commands">What changes the scene's files when an entity is moved. Without one there's no handle.</param>
internal sealed class SceneControls(Input input, SceneSession session, EditorSettings settings, ICommandRunner? commands)
{
    /// <summary>How far the mouse may move between press and release and still be a click, in pixels.</summary>
    private const float ClickSlack = 4f;

    /// <summary>The slowest the camera flies, in units a second, however near its pivot is.</summary>
    private const float SlowestFlight = 2f;

    private Drag _drag;
    private Vector2 _pressedAt;

    private enum Drag
    {
        None,

        /// <summary>The left button, which picks when it's let go where it went down.</summary>
        Click,

        /// <summary>The left button on an arrow of the move handle, which moves the entity along it.</summary>
        Move,

        /// <summary>
        /// The right button, which turns the camera: round its pivot, or on the spot as a person's head turns while
        /// Alt is held.
        /// </summary>
        Turn,

        /// <summary>The middle button, which slides the camera sideways.</summary>
        Pan,
    }

    public EditorSettings Settings => settings;

    /// <summary>The drag of the selected entity by its handle.</summary>
    public MoveDrag Handle { get; } = new(session, commands);

    /// <summary>Ends what the mouse was doing with nothing picked or moved, and gives back a mouse held for turning.</summary>
    public void LetGo()
    {
        if (_drag == Drag.Turn)
        {
            input.Mouse.Locked = false;
        }

        Handle.GiveUp();
        Handle.Hover(null);
        _drag = Drag.None;
    }

    /// <summary>Does what the mouse and keys ask for this tick.</summary>
    /// <param name="pane">Where the view is in the window, in interface units.</param>
    /// <param name="scale">How many of the mouse's pixels an interface unit is.</param>
    public void Steer(GameTime time, UiRect pane, float scale)
    {
        var mouse = input.Mouse;
        var camera = session.Camera;
        var at = mouse.Position / scale;

        // The mouse's place in the picture. That may be stretched while the window changes size, so the place is counted
        // across the view and then across the picture, whose shape the camera was drawn for.
        var point = new Vector2((at.X - pane.X) / pane.Width, (at.Y - pane.Y) / pane.Height) * Handle.Screen;

        // A press or a turn of the wheel on the interface, such as on a menu open over the view, never gets here: Super
        // keeps those from the game.
        bool over = pane.Contains(at.X, at.Y);
        bool began = over && _drag == Drag.None && Begin(point);

        // The tick a button goes down, the mouse has only moved on its way there, which is no part of the drag. That
        // tick is also when a mouse that has just been locked reports a jump from wherever it was.
        var moved = began ? Vector2.Zero : mouse.Delta;
        switch (_drag)
        {
            case Drag.Turn when input.Down(MouseButton.Right):
                Turn(moved);
                Fly(time);
                break;
            case Drag.Pan when input.Down(MouseButton.Middle):
                camera.Pan(moved, pane.Height * scale);
                break;
            case Drag.Move when !input.Pressed(Key.Escape):
                Move(point);
                break;
            case Drag.Click when input.Down(MouseButton.Left):
                break;
            case Drag.Click:
                // A view with no room, or with no picture yet, has nothing in it to pick.
                if (Vector2.Distance(mouse.Position, _pressedAt) <= ClickSlack * scale
                    && pane is { Width: > 0f, Height: > 0f } && Handle.Screen != Vector2.Zero)
                {
                    Pick(point);
                }

                _drag = Drag.None;
                break;
            default:
                LetGo();
                break;
        }

        if (over && mouse.Scroll != 0f && _drag is Drag.None or Drag.Click)
        {
            camera.Zoom(mouse.Scroll * Times(settings.ZoomSpeed));
        }

        // The camera stays where it is while something is dragged past it.
        if (input.Pressed(Key.F) && _drag != Drag.Move)
        {
            session.FrameSelection();
        }

        // Last, so the arrow that lights is the one a press would take hold of from where the camera is now.
        Handle.Hover(over && _drag == Drag.None ? point : null);
    }

    /// <summary>Starts what a button that went down at a point of the picture does, and says whether one did.</summary>
    private bool Begin(Vector2 point)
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
            _drag = Handle.Take(point) ? Drag.Move : Drag.Click;
            _pressedAt = input.Mouse.Position;
        }

        return _drag != Drag.None;
    }

    /// <summary>
    /// Turns the camera. The mouse is held for as long as the button is, so a long turn doesn't stop at the screen's
    /// edge. Alt is looked at every tick, so it can be pressed and let go in the middle of a turn.
    /// </summary>
    private void Turn(Vector2 moved)
    {
        input.Mouse.Locked = true;
        var turned = moved * Times(settings.TurnSpeed);
        if (input.Alt())
        {
            session.Camera.Look(settings.InvertLook ? turned with { Y = -turned.Y } : turned);
        }
        else
        {
            session.Camera.Orbit(turned);
        }
    }

    /// <summary>
    /// Flies with W, A, S and D, and Q and E for down and up, faster the further away the pivot is. The pivot flies
    /// along, so it works the same whichever way the camera is turning.
    /// </summary>
    private void Fly(GameTime time)
    {
        var way = new Vector3(Held(Key.D) - Held(Key.A), Held(Key.E) - Held(Key.Q), Held(Key.W) - Held(Key.S));
        if (way == Vector3.Zero)
        {
            return;
        }

        float speed = MathF.Max(session.Camera.Distance, SlowestFlight) * Times(settings.FlySpeed);
        if (input.Shift())
        {
            speed *= Times(settings.FastFlight);
        }

        session.Camera.Fly(Vector3.Normalize(way) * speed * time.TickSeconds);
    }

    private float Held(Key key) => input.Down(key) ? 1f : 0f;

    /// <summary>How many times the usual speed something goes, which is the usual for one that isn't a positive number.</summary>
    private static float Times(float speed) => float.IsFinite(speed) && speed > 0f ? speed : 1f;

    /// <summary>
    /// Moves the entity whose arrow is held to where the mouse is, in steps while Ctrl is held, and lets go of it there
    /// once the button is up. An arrow that was only clicked is a click on its entity: that stays selected, and the
    /// hierarchy shows where it is as it does for any other click on it.
    /// </summary>
    private void Move(Vector2 point)
    {
        if (!Handle.To(point, stepped: input.Ctrl()))
        {
            _drag = Drag.None;
        }
        else if (!input.Down(MouseButton.Left))
        {
            if (!Handle.Drop())
            {
                session.Select(session.Selected, reveal: true);
            }

            _drag = Drag.None;
        }
    }

    /// <summary>Selects what's under a point of the picture, or nothing when nothing is.</summary>
    private void Pick(Vector2 point)
    {
        var ray = session.Camera.Current.Ray(point, Handle.Screen);
        session.Select(ScenePlacement.Pick(session.Placed, ray), reveal: true);
    }
}
