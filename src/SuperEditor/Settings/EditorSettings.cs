using Super;

namespace SuperEditor.Settings;

/// <summary>
/// What a person set the editor to, kept between runs by <see cref="UserData"/>. The defaults are how the editor is
/// before anyone changes it. <see cref="SettingsCatalog"/> says what each value is called and how far it goes.
/// </summary>
public sealed class EditorSettings
{
    /// <summary>How many times bigger than usual the interface is drawn.</summary>
    public float InterfaceScale { get; set; } = 1f;

    /// <summary>
    /// Whether each frame waits for the display before it shows. Waiting keeps a frame or two in a queue, so the picture
    /// follows the hand later.
    /// </summary>
    public bool Vsync { get; set; }

    /// <summary>How far one notch of the wheel scrolls a list, times the usual distance.</summary>
    public float ScrollSpeed { get; set; } = 1f;

    /// <summary>Whether the game is built and writes its schemas when its code has changed.</summary>
    public bool RefreshSchemas { get; set; } = true;

    /// <summary>Whether the game is built a moment after it changed, and not only when Play is pressed.</summary>
    public bool BuildAhead { get; set; } = true;

    /// <summary>Whether the game is loaded out of sight once it's built, so that Play only has to show it.</summary>
    public bool KeepGameReady { get; set; } = true;

    /// <summary>Whether the game plays in the editor's Game tab, and not in a window of its own.</summary>
    public bool PlayInside { get; set; } = true;

    /// <summary>Whether the Game panel takes the room of all the panels while a game plays in it.</summary>
    public bool MaximizeGame { get; set; }

    /// <summary>Whether a game that plays in the Game tab covers the whole screen, with nothing of the editor round it.</summary>
    public bool BorderlessGame { get; set; }

    /// <summary>Whether the game plays without sound.</summary>
    public bool MuteGame { get; set; }

    /// <summary>Whether Windows opens a scene file with the editor on a double click.</summary>
    public bool OpenSceneFiles { get; set; } = true;

    /// <summary>The angle the scene view covers from top to bottom, in degrees.</summary>
    public float FieldOfView { get; set; } = 50f;

    /// <summary>How far a pixel of mouse turns the camera, times the usual turn.</summary>
    public float TurnSpeed { get; set; } = 1f;

    /// <summary>How far one notch of the wheel zooms the camera, times the usual zoom.</summary>
    public float ZoomSpeed { get; set; } = 1f;

    /// <summary>How fast the camera flies, times the usual speed.</summary>
    public float FlySpeed { get; set; } = 1f;

    /// <summary>How many times faster the camera flies while Shift is held.</summary>
    public float FastFlight { get; set; } = 3f;

    /// <summary>Whether looking round goes up when the mouse goes down, as a plane's stick does.</summary>
    public bool InvertLook { get; set; }

    /// <summary>Whether the scene view draws its grid.</summary>
    public bool ShowGrid { get; set; } = true;

    /// <summary>How far apart the places are that an entity is snapped to, in the numbers of its file.</summary>
    public float SnapStep { get; set; } = 0.25f;

    /// <summary>How many degrees at a time an entity is turned by when turning it snaps.</summary>
    public float SnapAngle { get; set; } = 15f;

    /// <summary>How much at a time an entity's scale changes by when scaling it snaps, in the numbers of its file.</summary>
    public float SnapScale { get; set; } = 0.1f;

    /// <summary>
    /// Whether an entity dragged by its handle moves in steps of <see cref="SnapStep"/>, turns in steps of
    /// <see cref="SnapAngle"/> and is scaled in steps of <see cref="SnapScale"/>. Ctrl held during the drag does the
    /// other of the two.
    /// </summary>
    public bool SnapWhileMoving { get; set; }

    /// <summary>
    /// How much of the scene view's width and height the scene is drawn with, from 0.5 to 1. Under 1 it's drawn with
    /// fewer pixels and stretched, which is faster and softer.
    /// </summary>
    public float RenderScale { get; set; } = 1f;

    /// <summary>Whether things in the scene view shade each other from the sun.</summary>
    public bool SunShadows { get; set; } = true;

    /// <summary>Whether the scene view draws the small shadows where things touch, which the sun's own are too coarse for.</summary>
    public bool ContactShadows { get; set; } = true;

    /// <summary>Whether the scene view darkens corners and creases, where less light gets in.</summary>
    public bool AmbientOcclusion { get; set; } = true;

    /// <summary>Whether the scene view smooths jagged edges.</summary>
    public bool AntiAliasing { get; set; } = true;

    /// <summary>
    /// The shortcuts that someone gave other keys, by their ids: the keys, such as <c>Ctrl+Shift+F</c>, or nothing for one
    /// that has none any more. The rest have the keys that <see cref="Keyboard.Shortcuts"/> gives them.
    /// </summary>
    public Dictionary<string, string> Shortcuts { get; set; } = [];
}
