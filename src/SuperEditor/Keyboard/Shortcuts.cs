using Super;
using SuperEditor.SceneView;

namespace SuperEditor.Keyboard;

/// <summary>Shortcuts that belong together, under a title of their own in the settings window.</summary>
public sealed record ShortcutGroup(string Title, IReadOnlyList<Shortcut> Items);

/// <summary>
/// Every shortcut of the editor. What reads the keys, the menus, the tooltips and the settings window all ask here, so a
/// new one is an entry here and a place that reads it.
/// </summary>
/// <remarks>
/// The arrows, Enter, Tab and Escape aren't here: they move through lists and fields and give things up, as in any
/// program, and can't be changed.
/// </remarks>
public static class Shortcuts
{
    private const KeyPlace Entries = KeyPlace.Scene | KeyPlace.Records | KeyPlace.Flying;
    private const KeyPlace SceneAndFlying = KeyPlace.Scene | KeyPlace.Flying;

    public static Shortcut Play { get; } = new("shortcuts.play", "Play",
        "Starts the game, or stops it while it plays.", new(Key.F5), KeyPlace.Anywhere, "start", "run", "launch", "toggle");

    public static Shortcut Stop { get; } = new("shortcuts.stop", "Stop",
        "Stops the game or its build, also while the game in the Game tab has the keyboard.", new(Key.F6), KeyPlace.Anywhere, "end", "quit", "kill", "toggle");

    public static Shortcut Borderless { get; } = new("shortcuts.borderless", "Borderless game",
        "Turns Borderless on play on or off while a game is going, also while it has the keyboard.", new(Key.F11), KeyPlace.Anywhere, "fullscreen", "full screen", "toggle");

    public static Shortcut Palette { get; } = new("shortcuts.palette", "Command palette",
        "Opens the box that finds commands, files and records.", new(Key.P, Ctrl: true), KeyPlace.Anywhere, "search", "quick open", "find");

    public static Shortcut PaletteToo { get; } = new("shortcuts.palette-too", "Command palette, second keys",
        "Does the same, and a function key does it from a text field too.", new(Key.F1), KeyPlace.Anywhere, "search", "quick open", "find");

    public static Shortcut Settings { get; } = new("shortcuts.settings", "Settings",
        "Opens and closes this window.", new(Key.Comma, Ctrl: true), KeyPlace.Anywhere, "preferences", "options");

    public static Shortcut Projects { get; } = new("shortcuts.projects", "Projects",
        "Closes this project and shows the window with every project.", new(Key.O, Ctrl: true, Shift: true), KeyPlace.Anywhere, "open", "switch", "recent", "close project");

    public static Shortcut SceneTab { get; } = new("shortcuts.scene-tab", "Show the scene",
        "Brings the Scene tab to the front.", new(Key.D1, Ctrl: true), KeyPlace.Anywhere, "tab", "panel", "switch");

    public static Shortcut GameTab { get; } = new("shortcuts.game-tab", "Show the game",
        "Brings the Game tab to the front.", new(Key.D2, Ctrl: true), KeyPlace.Anywhere, "tab", "panel", "switch");

    public static Shortcut NextScene { get; } = new("shortcuts.next-scene", "Next scene",
        "Shows the open scene in the next tab.", new(Key.PageDown, Ctrl: true), KeyPlace.Anywhere, "tab", "switch", "forward");

    public static Shortcut PreviousScene { get; } = new("shortcuts.previous-scene", "Previous scene",
        "Shows the open scene in the tab before.", new(Key.PageUp, Ctrl: true), KeyPlace.Anywhere, "tab", "switch", "back");

    public static Shortcut CloseScene { get; } = new("shortcuts.close-scene", "Close scene",
        "Closes the tab of the scene that shows.", new(Key.W, Ctrl: true), KeyPlace.Anywhere, "tab");

    public static Shortcut Undo { get; } = new("shortcuts.undo", "Undo",
        "Takes back the last change.", new(Key.Z, Ctrl: true), KeyPlace.Anywhere, "back", "revert");

    public static Shortcut Redo { get; } = new("shortcuts.redo", "Redo",
        "Does what was taken back again.", new(Key.Y, Ctrl: true), KeyPlace.Anywhere, "again", "repeat");

    public static Shortcut RedoToo { get; } = new("shortcuts.redo-too", "Redo, second keys",
        "Does the same as Redo.", new(Key.Z, Ctrl: true, Shift: true), KeyPlace.Anywhere, "again", "repeat");

    public static Shortcut Rename { get; } = new("shortcuts.rename", "Rename",
        "Starts typing another name for the selected entity or record.", new(Key.F2), Entries, "name", "id");

    public static Shortcut Duplicate { get; } = new("shortcuts.duplicate", "Duplicate",
        "Copies the selected entities or the selected record.", new(Key.D, Ctrl: true), Entries, "copy", "clone");

    public static Shortcut Delete { get; } = new("shortcuts.delete", "Delete",
        "Removes the selected entities or records.", new(Key.Delete), Entries, "remove", "erase");

    public static Shortcut SelectAll { get; } = new("shortcuts.select-all", "Select all",
        "Selects every entity or record, or the whole log while the mouse is over it.", new(Key.A, Ctrl: true), KeyPlace.Anywhere, "everything");

    public static Shortcut Copy { get; } = new("shortcuts.copy", "Copy from the log",
        "Copies the text that's selected in the log.", new(Key.C, Ctrl: true), KeyPlace.Anywhere, "clipboard");

    public static Shortcut Frame { get; } = new("shortcuts.frame", "Frame selection",
        "Looks at what's selected, or at the whole scene.", new(Key.F), SceneAndFlying, "focus", "center", "camera", "zoom");

    public static Shortcut AimCamera { get; } = new("shortcuts.aim-camera", "Align camera with view",
        "Gives the selected camera the view there is now.", new(Key.F, Ctrl: true, Shift: true), SceneAndFlying, "aim", "match");

    public static Shortcut Move { get; } = new("shortcuts.move", "Move handle",
        "Picks the arrows that move what's selected.", new(Key.W), KeyPlace.Scene, "translate", "position", "tool");

    public static Shortcut Rotate { get; } = new("shortcuts.rotate", "Rotate handle",
        "Picks the rings that turn what's selected.", new(Key.E), KeyPlace.Scene, "turn", "tool");

    public static Shortcut Scale { get; } = new("shortcuts.scale", "Scale handle",
        "Picks the boxes that make what's selected bigger or smaller.", new(Key.R), KeyPlace.Scene, "size", "resize", "tool");

    public static Shortcut Snap { get; } = new("shortcuts.snap", "Snap to grid",
        "Puts what's selected at the nearest place of the snap grid.", new(Key.G, Ctrl: true), SceneAndFlying, "align", "round");

    public static Shortcut Floor { get; } = new("shortcuts.floor", "Drop to the floor",
        "Puts what's selected on what's below it, or on the ground.", new(Key.End), KeyPlace.Scene, "ground", "land");

    public static Shortcut Perspective { get; } = View("perspective", "Perspective", "Goes back to the usual view with depth.", new(Key.KeyPad5));

    public static Shortcut Top { get; } = View("top", "Top", "Looks straight down.", new(Key.KeyPad7));

    public static Shortcut Bottom { get; } = View("bottom", "Bottom", "Looks straight up.", new(Key.KeyPad7, Ctrl: true));

    public static Shortcut Front { get; } = View("front", "Front", "Looks at the scene from the front.", new(Key.KeyPad1));

    public static Shortcut Back { get; } = View("back", "Back", "Looks at the scene from the back.", new(Key.KeyPad1, Ctrl: true));

    public static Shortcut Right { get; } = View("right", "Right", "Looks at the scene from the right.", new(Key.KeyPad3));

    public static Shortcut Left { get; } = View("left", "Left", "Looks at the scene from the left.", new(Key.KeyPad3, Ctrl: true));

    public static Shortcut FlyForward { get; } = Fly("forward", "Fly forward", new(Key.W));

    public static Shortcut FlyBack { get; } = Fly("back", "Fly back", new(Key.S));

    public static Shortcut FlyLeft { get; } = Fly("left", "Fly left", new(Key.A));

    public static Shortcut FlyRight { get; } = Fly("right", "Fly right", new(Key.D));

    public static Shortcut FlyUp { get; } = Fly("up", "Fly up", new(Key.E));

    public static Shortcut FlyDown { get; } = Fly("down", "Fly down", new(Key.Q));

    public static Shortcut Preview { get; } = new("shortcuts.preview", "Look at a file large",
        "Shows the selected file over the window, and puts it away again.", new(Key.Space), KeyPlace.Files, "preview", "enlarge", "zoom");

    public static Shortcut FolderUp { get; } = new("shortcuts.folder-up", "Folder above",
        "Opens the folder that this one is in.", new(Key.Backspace), KeyPlace.Files, "parent", "up", "back");

    /// <summary>The shortcuts in the groups the settings window has them in. It's the same list every time.</summary>
    public static IReadOnlyList<ShortcutGroup> Groups { get; } =
    [
        new("Game", [Play, Stop, Borderless]),
        new("Window", [Palette, PaletteToo, Settings, Projects, SceneTab, GameTab, NextScene, PreviousScene, CloseScene]),
        new("Editing", [Undo, Redo, RedoToo, Rename, Duplicate, Delete, SelectAll, Copy]),
        new("Scene view", [Frame, AimCamera, Move, Rotate, Scale, Snap, Floor]),
        new("Sides of the scene", [Perspective, Top, Bottom, Front, Back, Right, Left]),
        new("Flying", [FlyForward, FlyBack, FlyLeft, FlyRight, FlyUp, FlyDown]),
        new("Files", [Preview, FolderUp]),
    ];

    /// <summary>Every shortcut, in the groups' order.</summary>
    public static IReadOnlyList<Shortcut> All { get; } = [.. Groups.SelectMany(group => group.Items)];

    /// <summary>The shortcut that looks at the scene from a side.</summary>
    public static Shortcut Of(CameraView view) => view switch
    {
        CameraView.Perspective => Perspective,
        CameraView.Top => Top,
        CameraView.Bottom => Bottom,
        CameraView.Front => Front,
        CameraView.Back => Back,
        CameraView.Right => Right,
        _ => Left,
    };

    private static Shortcut View(string id, string label, string description, KeyChord keys) =>
        new("shortcuts.view-" + id, label, description, keys, KeyPlace.Scene, "view", "side", "camera", "numpad");

    private static Shortcut Fly(string id, string label, KeyChord key) =>
        new("shortcuts.fly-" + id, label, "Works while the right button is held over the scene view.", key, KeyPlace.Flying, "wasd", "camera", "movement");
}
