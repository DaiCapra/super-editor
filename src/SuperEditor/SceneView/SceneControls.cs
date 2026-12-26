using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Scenes;
using SuperEditor.Settings;

namespace SuperEditor.SceneView;

/// <summary>
/// What the mouse and keys do over the scene view. The right button turns its camera: round its pivot, or on the spot as
/// a person's head turns while Alt is held. The middle one slides the camera sideways, and the left one drags the
/// selected entity by its handle, picks when it's let go where it went down, and else drags a box that selects what's
/// in it, along with what's selected while Shift or Ctrl is held. The settings are read every tick, so a change to them shows without anyone passing it on.
/// </summary>
internal sealed class SceneControls(Input input, SceneSession session, EditorSettings settings, ICommandRunner commands)
{
    /// <summary>How far the mouse may move between press and release and still be a click, in pixels.</summary>
    private const float ClickSlack = 4f;

    /// <summary>The slowest the camera flies, in units a second, however near its pivot is.</summary>
    private const float SlowestFlight = 2f;

    /// <summary>The button that went down over the view, for as long as what it does goes on.</summary>
    private MouseButton? _button;

    /// <summary>Where in the view the left button went down, in interface units from the view's corner.</summary>
    private Vector2 _pressedIn;

    /// <summary>
    /// The box being dragged over the view to select what's in it, as two of its corners in interface units from the
    /// view's corner, or null while none is. It starts once the mouse has gone further than a click allows.
    /// </summary>
    public (Vector2 From, Vector2 To)? Box { get; private set; }

    /// <summary>Whether the left button is dragging something: the selected entity by its handle, or a box.</summary>
    public bool Dragging => Handle.Holds || Box is not null;

    /// <summary>The drag of the selected entity by its handle.</summary>
    public MoveDrag Handle { get; } = new(session, commands);

    /// <summary>Ends what the mouse was doing with nothing picked or moved, and gives back a mouse held for turning.</summary>
    public void LetGo()
    {
        if (_button == MouseButton.Right)
        {
            input.Mouse.Locked = false;
        }

        Handle.GiveUp();
        Handle.Hover(null);
        Box = null;
        _button = null;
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
        var inPane = new Vector2(at.X - pane.X, at.Y - pane.Y);
        var toPicture = Handle.Screen / new Vector2(pane.Width, pane.Height);
        var point = inPane * toPicture;

        // A press or a turn of the wheel on the interface, such as on a menu open over the view, never gets here: Super
        // keeps those from the game.
        bool over = pane.Contains(at.X, at.Y);
        bool began = over && _button is null && Begin(point);
        if (began)
        {
            _pressedIn = inPane;
        }

        // The tick a button goes down, the mouse has only moved on its way there, which is no part of the drag. That
        // tick is also when a mouse that has just been locked reports a jump from wherever it was.
        var moved = began ? Vector2.Zero : mouse.Delta;
        switch (_button)
        {
            case MouseButton.Right when input.Down(MouseButton.Right):
                Turn(moved);
                Fly(time);
                break;
            case MouseButton.Middle when input.Down(MouseButton.Middle):
                camera.Pan(moved, pane.Height * scale);
                break;
            case MouseButton.Left when Handle.Holds && !input.Pressed(Key.Escape):
                Move(point);
                break;
            case MouseButton.Left when !Handle.Holds && input.Down(MouseButton.Left) && !input.Pressed(Key.Escape):
                // Past what a click allows it's a box, which stays one when the mouse comes back. It ends at the view's edge.
                if (Box is not null || Vector2.Distance(inPane, _pressedIn) > ClickSlack)
                {
                    Box = (_pressedIn, Vector2.Clamp(inPane, Vector2.Zero, new Vector2(pane.Width, pane.Height)));
                }

                break;
            case MouseButton.Left when !Handle.Holds && !input.Down(MouseButton.Left):
                // A view with no room, or with no picture yet, has nothing in it to pick.
                if (pane is { Width: > 0f, Height: > 0f } && Handle.Screen != Vector2.Zero)
                {
                    if (Box is { } box)
                    {
                        SelectIn(ScenePlacement.Inside(session.Placed, camera.Current, Handle.Screen, box.From * toPicture, box.To * toPicture));
                    }
                    else
                    {
                        Click(ScenePlacement.Pick(session.Placed, camera.Current.Ray(point, Handle.Screen)));
                    }
                }

                Box = null;
                _button = null;
                break;
            default:
                LetGo();
                break;
        }

        if (over && mouse.Scroll != 0f && !Handle.Holds && _button is null or MouseButton.Left)
        {
            camera.Zoom(mouse.Scroll * Times(settings.ZoomSpeed));
        }

        // The camera stays where it is while something is dragged past it.
        if (input.Pressed(Key.F) && !Handle.Holds)
        {
            session.FrameSelection();
        }

        // Last, so the arrow that lights is the one a press would take hold of from where the camera is now.
        Handle.Hover(over && _button is null ? point : null);
    }

    /// <summary>
    /// Selects what a click hit, or nothing for a click on nothing. With Shift or Ctrl it's added to the selected ones,
    /// or taken out when it's one of them, and a click on nothing leaves them as they are.
    /// </summary>
    private void Click(string? picked)
    {
        if (!input.Shift() && !input.Ctrl())
        {
            session.Select(picked, reveal: true);
        }
        else if (picked is not null)
        {
            session.Pick(picked, reveal: true);
        }
    }

    /// <summary>
    /// Selects what a box was dragged over any part of, which is nothing for a box over nothing. With Shift or Ctrl it's added to
    /// the selected ones.
    /// </summary>
    private void SelectIn(IReadOnlyList<string> boxed)
    {
        if (boxed.Count == 0)
        {
            Click(null);
        }
        else
        {
            session.SelectSeveral(input.Shift() || input.Ctrl() ? [.. session.Selection, .. boxed] : boxed, reveal: true);
        }
    }

    /// <summary>Starts what a button that went down at a point of the picture does, and says whether one did.</summary>
    private bool Begin(Vector2 point)
    {
        _button = input.Pressed(MouseButton.Right) ? MouseButton.Right
            : input.Pressed(MouseButton.Middle) ? MouseButton.Middle
            : input.Pressed(MouseButton.Left) ? MouseButton.Left
            : null;
        if (_button == MouseButton.Left)
        {

            // With Shift it's a click that adds to what's selected or takes out of it, on the handle's own entity too.
            if (!input.Shift())
            {
                Handle.Take(point);
            }
        }

        return _button is not null;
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
    /// Moves the entity whose arrow is held to where the mouse is, in steps of the settings' while Ctrl is held, and lets go of it there
    /// once the button is up. An arrow that was only clicked is a click on its entity: that stays selected, and the
    /// hierarchy shows where it is as it does for any other click on it.
    /// </summary>
    private void Move(Vector2 point)
    {
        // Ctrl does the other of what the toolbar's toggle says.
        bool snaps = settings.SnapWhileMoving != input.Ctrl();
        bool moves = Handle.To(point, snaps ? SnapGrid.StepOf(settings) : null);
        if (moves && input.Down(MouseButton.Left))
        {
            return;
        }

        if (moves && !Handle.Drop())
        {
            session.RevealSelected();
        }

        _button = null;
    }
}
