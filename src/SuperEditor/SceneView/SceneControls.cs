using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Keyboard;
using SuperEditor.Records;
using SuperEditor.Scenes;
using SuperEditor.Settings;

namespace SuperEditor.SceneView;

/// <summary>
/// What the mouse and keys do over the scene view. The camera is moved as in Unity: the right button looks round on the
/// spot and flies with the keys, where the wheel sets how fast, and the middle one slides the camera, or puts what it
/// clicks in the middle. With Alt the left button turns round the pivot, the right one zooms, and Ctrl and the left one
/// slide. Without Alt the left one drags the selected entity by its handle, picks when it's let go where it went down,
/// and else drags a box that selects what's in it, along with what's selected while Shift or Ctrl is held. The number pad
/// looks straight along an axis, as in Blender. The settings are read every tick, so a change to them shows without
/// anyone passing it on.
/// </summary>
/// <param name="sources">What the view is of, which is what's clicked and dragged.</param>
/// <param name="drawing">What says which handle is picked, which the keys change.</param>
/// <param name="change">Changes the settings in a way that's kept. Without it they're only changed for this run.</param>
/// <param name="records">What has the schema of a game's own components, for the shapes it gives them.</param>
internal sealed class SceneControls(
    Input input, SceneSession session, SceneSources sources, EditorSettings settings, ICommandRunner commands, SceneDrawing drawing,
    Action<Action<EditorSettings>>? change = null, RecordFolder? records = null)
{
    /// <summary>What a button does while it's held. The keys held as it goes down decide, and letting go of those changes nothing.</summary>
    private enum Job
    {
        Select,
        Look,
        Orbit,
        Slide,
        Zoom,
    }


    /// <summary>How far the mouse may move between press and release and still be a click, in pixels.</summary>
    private const float ClickSlack = 4f;

    /// <summary>How fast the camera sets out flying, in units a second.</summary>
    private const float UsualFlight = 9f;

    /// <summary>How many times faster the camera flies for every second it keeps going.</summary>
    private const float SpeedUp = 1.8f;

    /// <summary>How long the camera takes to do most of a change of its flight, in seconds, so it starts and stops softly.</summary>
    private const float EaseSeconds = 0.1f;

    /// <summary>The speed at which a flight that's ending is over, in units a second.</summary>
    private const float Stopped = 0.05f;

    /// <summary>How many times further the camera slides or zooms with the mouse while Shift is held.</summary>
    private const float FastSlide = 4f;
    private const float FastZoom = 3f;

    /// <summary>How many notches of the wheel a pixel of a zooming drag is.</summary>
    private const float NotchesPerPixel = 0.03f;

    /// <summary>How long the fly speed shows once the wheel has changed it, in seconds.</summary>
    private const float SpeedShownFor = 1f;

    /// <summary>The setting the wheel changes while flying, which says how far it goes and in what steps.</summary>
    private static readonly NumberSetting FlySpeed =
        SettingsCatalog.All.OfType<NumberSetting>().Single(setting => setting.Id == "camera.fly-speed");

    /// <summary>The button that went down over the view, for as long as what it does goes on.</summary>
    private MouseButton? _button;

    /// <summary>What <see cref="_button"/> does.</summary>
    private Job _job;

    /// <summary>Where in the view the button went down, in interface units from the view's corner.</summary>
    private Vector2 _pressedIn;

    /// <summary>Whether the mouse has gone further since then than a click allows.</summary>
    private bool _strayed;

    /// <summary>How the camera is flying: to the right, up and forwards, in units a second.</summary>
    private Vector3 _flight;

    /// <summary>How many times faster than it set out the camera flies by now, or zero while no key flies it.</summary>
    private float _pace;

    /// <summary>For how many more seconds the fly speed shows.</summary>
    private float _speedShows;

    /// <summary>The fly speed as it reads, such as <c>1.5×</c>, for a moment after the wheel has changed it, and else null.</summary>
    public string? FlySpeedShown => _speedShows > 0f ? FlySpeed.Format(settings.FlySpeed) : null;

    /// <summary>
    /// The box being dragged over the view to select what's in it, as two of its corners in interface units from the
    /// view's corner, or null while none is. It starts once the mouse has gone further than a click allows.
    /// </summary>
    public (Vector2 From, Vector2 To)? Box { get; private set; }

    /// <summary>Whether the left button is dragging something: the selected entity by its handle, or a box.</summary>
    public bool Dragging => Handle.Holds || Box is not null;

    /// <summary>The drag of the selected entities by the handle on one of them.</summary>
    public MoveDrag Handle { get; } = new(sources, session, commands, drawing, records);

    /// <summary>Ends what the mouse and keys were doing with nothing picked or moved, and the camera's flight with it.</summary>
    public void LetGo()
    {
        End();
        StopFlying();
        _speedShows = 0f;
    }

    /// <summary>Ends what the mouse was doing with nothing picked or moved, and gives back a mouse held for the camera.</summary>
    private void End()
    {
        if (_button is not null && _job is Job.Look or Job.Orbit or Job.Zoom)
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
    /// <param name="keys">Whether the keys are the view's. The ones that go with a button of the mouse always are.</param>
    public void Steer(GameTime time, UiRect pane, float scale, bool keys = true)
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
            _strayed = false;
        }

        _strayed |= Vector2.Distance(inPane, _pressedIn) > ClickSlack;
        _speedShows = MathF.Max(0f, _speedShows - time.TickSeconds);

        // The tick a button goes down, the mouse has only moved on its way there, which is no part of the drag. That
        // tick is also when a mouse that has just been locked reports a jump from wherever it was.
        var moved = began ? Vector2.Zero : mouse.Delta;
        bool down = _button is { } held && input.Down(held);
        Job? job = _button is null ? null : _job;
        switch (job)
        {
            case Job.Look when down:
                Hold();
                var turned = moved * Times(settings.TurnSpeed);
                camera.Look(settings.InvertLook ? turned with { Y = -turned.Y } : turned);
                break;
            case Job.Orbit when down:
                Hold();
                camera.Orbit(moved * Times(settings.TurnSpeed));
                break;
            case Job.Zoom when down:
                // Right and down are nearer.
                Hold();
                float pixels = (moved.X + moved.Y) * (input.Shift() ? FastZoom : 1f);
                camera.Zoom(pixels * NotchesPerPixel * Times(settings.ZoomSpeed));
                break;
            case Job.Slide when down:
                camera.Pan(input.Shift() ? moved * FastSlide : moved, pane.Height * scale);
                break;
            case Job.Slide when _button == MouseButton.Middle && !_strayed && Handle.Screen != Vector2.Zero:
                if (ScenePlacement.Touched(sources.Now.Placed, camera.Current, Handle.Screen, point) is { } touched)
                {
                    camera.Center(touched);
                }

                End();
                break;
            case Job.Select when Handle.Holds && !input.Pressed(Key.Escape):
                Move(point, time.TickSeconds);
                break;
            case Job.Select when !Handle.Holds && down && !input.Pressed(Key.Escape):
                // Past what a click allows it's a box, which stays one when the mouse comes back. It ends at the view's edge.
                if (_strayed)
                {
                    Box = (_pressedIn, Vector2.Clamp(inPane, Vector2.Zero, new Vector2(pane.Width, pane.Height)));
                }

                break;
            case Job.Select when !Handle.Holds && !down:
                // A view with no room, or with no picture yet, has nothing in it to pick.
                if (pane is { Width: > 0f, Height: > 0f } && Handle.Screen != Vector2.Zero)
                {
                    if (Box is { } box)
                    {
                        sources.Now.SelectIn(ScenePlacement.Inside(sources.Now.Placed, camera.Current, Handle.Screen, box.From * toPicture, box.To * toPicture), Adds);
                    }
                    else
                    {
                        var hit = ScenePlacement.Hit(sources.Now.Placed, camera.Current, Handle.Screen, point);
                        sources.Now.Click(hit?.Owner, Adds, hit?.Key);
                    }
                }

                Box = null;
                _button = null;
                break;
            default:
                End();
                break;
        }

        // Every tick, as a flight takes a moment to end.
        bool looks = _button is not null && _job == Job.Look;
        Fly(time, looks);
        if (mouse.Scroll != 0f && looks)
        {
            ChangeFlySpeed(mouse.Scroll);
        }
        else if (mouse.Scroll != 0f && over && !Handle.Holds && (_button is null || _job == Job.Select))
        {
            float notches = mouse.Scroll * Times(settings.ZoomSpeed);
            if (input.Alt() && Handle.Screen != Vector2.Zero)
            {
                camera.ZoomTowards(camera.Current.Ray(point, Handle.Screen), notches);
            }
            else
            {
                camera.Zoom(notches);
            }
        }

        // The camera stays where it is while something is dragged past it.
        if (keys && !Handle.Holds)
        {
            if (Pressed(Shortcuts.AimCamera))
            {
                AimCamera();
            }
            else if (Pressed(Shortcuts.Frame))
            {
                StopFlying();
                sources.Now.FrameSelection();
            }
        }

        if (keys)
        {
            HandleKeys();
            ViewKeys();
        }

        // Last, so the arrow that lights is the one a press would take hold of from where the camera is now. With Alt a
        // press is the camera's.
        Handle.Hover(over && !mouse.OverUi && _button is null && !input.Alt() ? point : null);
    }

    /// <summary>
    /// Gives the selected entity's camera the view there is now, with the keys that do it in Unity too. In the running game
    /// nothing happens, as a game moves its own camera.
    /// </summary>
    private void AimCamera()
    {
        if (sources.Live is null && CameraAim.Command(session) is { } command)
        {
            commands.Run(command);
        }
    }

    /// <summary>
    /// Picks a handle, and puts what's selected on the floor. While a button is held the keys are for what that does: with
    /// the right one they fly.
    /// </summary>
    private void HandleKeys()
    {
        if (_button is not null)
        {
            return;
        }

        drawing.Tool = Pressed(Shortcuts.Move) ? HandleTool.Move
            : Pressed(Shortcuts.Rotate) ? HandleTool.Rotate
            : Pressed(Shortcuts.Scale) ? HandleTool.Scale
            : drawing.Tool;
        if (Pressed(Shortcuts.Floor))
        {
            sources.Now.DropToFloor();
        }
    }

    /// <summary>
    /// Looks from another side, with the number pad unless someone gave the sides other keys. While a button is held the
    /// camera is that one's.
    /// </summary>
    private void ViewKeys()
    {
        if (_button is not null)
        {
            return;
        }

        foreach (var side in CameraViews.All)
        {
            if (Pressed(Shortcuts.Of(side)))
            {
                StopFlying();
                session.Camera.LookFrom(side);
                return;
            }
        }
    }

    private bool Pressed(Shortcut shortcut) => input.Pressed(shortcut.In(settings));

    /// <summary>Whether a click or a box adds to what's selected, or takes out of it, and else it's only what it hits.</summary>
    private bool Adds => input.Shift() || input.Ctrl();

    /// <summary>Starts what a button that went down at a point of the picture does, and says whether one did.</summary>
    private bool Begin(Vector2 point)
    {
        _button = input.Pressed(MouseButton.Right) ? MouseButton.Right
            : input.Pressed(MouseButton.Middle) ? MouseButton.Middle
            : input.Pressed(MouseButton.Left) ? MouseButton.Left
            : null;
        if (_button is null)
        {
            return false;
        }

        _job = (_button, input.Alt()) switch
        {
            (MouseButton.Middle, _) => Job.Slide,
            (MouseButton.Right, false) => Job.Look,
            (MouseButton.Right, true) => Job.Zoom,
            (_, true) => input.Ctrl() ? Job.Slide : Job.Orbit,
            _ => Job.Select,
        };

        if (_job == Job.Select && sources.Waits)
        {
            _button = null;
            return false;
        }

        // What's left of a flight would pull the camera away from under anything else.
        if (_job != Job.Look)
        {
            StopFlying();
        }

        // With Shift it's a click that adds to what's selected or takes out of it, on the handle's own entity too.
        if (_job == Job.Select && !input.Shift())
        {
            Handle.Take(point);
        }

        return true;
    }

    /// <summary>Holds the mouse where it is for as long as the button is down, so a long drag doesn't stop at the screen's edge.</summary>
    private void Hold() => input.Mouse.Locked = true;

    /// <summary>
    /// Flies with the keys for that, W, A, S and D to begin with, and Q and E for down and up, while the camera looks round. It goes faster the longer it
    /// goes on, and starts and stops softly, so it glides on for a moment once the keys or the button are let go.
    /// </summary>
    private void Fly(GameTime time, bool looks)
    {
        var way = looks
            ? new Vector3(
                Held(Shortcuts.FlyRight) - Held(Shortcuts.FlyLeft),
                Held(Shortcuts.FlyUp) - Held(Shortcuts.FlyDown),
                Held(Shortcuts.FlyForward) - Held(Shortcuts.FlyBack))
            : Vector3.Zero;
        var wanted = Vector3.Zero;
        if (way == Vector3.Zero)
        {
            _pace = 0f;
        }
        else
        {
            _pace = _pace == 0f ? 1f : _pace * MathF.Pow(SpeedUp, time.TickSeconds);
            float speed = UsualFlight * _pace * Times(settings.FlySpeed) * (input.Shift() ? Times(settings.FastFlight) : 1f);
            wanted = Vector3.Normalize(way) * speed;
        }

        _flight = Vector3.Lerp(wanted, _flight, MathF.Exp(-time.TickSeconds / EaseSeconds));
        if (wanted == Vector3.Zero && _flight.Length() < Stopped)
        {
            _flight = Vector3.Zero;
            return;
        }

        session.Camera.Fly(_flight * time.TickSeconds);
    }

    private void StopFlying()
    {
        _flight = Vector3.Zero;
        _pace = 0f;
    }

    /// <summary>Makes the camera fly faster by this many steps of the setting, or slower for a negative number, and shows how fast.</summary>
    private void ChangeFlySpeed(float notches)
    {
        float speed = Math.Clamp(Times(settings.FlySpeed) + notches * FlySpeed.Step, FlySpeed.Min, FlySpeed.Max);
        if (change is null)
        {
            FlySpeed.Set(settings, speed);
        }
        else
        {
            change(values => FlySpeed.Set(values, speed));
        }

        _speedShows = SpeedShownFor;
    }

    private float Held(Shortcut shortcut) => shortcut.In(settings) is { } keys && input.Down(keys.Key) ? 1f : 0f;

    /// <summary>How many times the usual speed something goes, which is the usual for one that isn't a positive number.</summary>
    private static float Times(float speed) => float.IsFinite(speed) && speed > 0f ? speed : 1f;

    /// <summary>
    /// Has the handle that's held follow the mouse, in steps of the settings' while Ctrl is held, and lets go of it there
    /// once the button is up. One that was only clicked is a click on its entity: that stays selected, and the
    /// hierarchy shows where it is as it does for any other click on it. With Shift held as it's let go, something that
    /// physics moves in the running game is flung.
    /// </summary>
    private void Move(Vector2 point, float seconds)
    {
        Handle.Follow(point, seconds);
        Handle.Flings = input.Shift();

        // Ctrl does the other of what the toolbar's toggle says.
        bool snaps = settings.SnapWhileMoving != input.Ctrl();
        bool moves = Handle.To(point, snaps ? SnapGrid.StepOf(settings, Handle.Steps) : null);
        if (moves && input.Down(MouseButton.Left))
        {
            return;
        }

        if (moves && !Handle.Drop())
        {
            sources.Now.RevealSelected();
        }

        _button = null;
    }
}
