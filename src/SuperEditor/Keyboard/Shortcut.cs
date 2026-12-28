using SuperEditor.Settings;

namespace SuperEditor.Keyboard;

/// <summary>Where a shortcut's keys are read. Two with the same keys clash only when one place reads both.</summary>
[Flags]
public enum KeyPlace
{
    /// <summary>The scene view, the hierarchy and the running game's entities.</summary>
    Scene = 1,
    Records = 2,
    Files = 4,

    /// <summary>The scene view while the right button is held, when bare keys fly the camera.</summary>
    Flying = 8,
    Anywhere = Scene | Records | Files | Flying,
}

/// <summary>
/// Something the editor does for keys that a person can change. <see cref="Shortcuts"/> lists them all.
/// </summary>
/// <param name="Id">A name for it that never changes, such as <c>shortcuts.undo</c>.</param>
/// <param name="Label">What the settings window calls it.</param>
/// <param name="Description">One sentence that says what it does.</param>
/// <param name="Default">The keys it has before anyone changes them.</param>
/// <param name="Place">Where its keys are read.</param>
/// <param name="Keywords">Other words people know it by, so a search finds it by those too.</param>
public sealed record Shortcut(string Id, string Label, string Description, KeyChord Default, KeyPlace Place, params string[] Keywords)
{
    /// <summary>Whether it goes on for as long as its key is held, so that Ctrl, Shift and Alt are no part of it.</summary>
    public bool IsHeld => Place == KeyPlace.Flying;

    private bool IsSwitch => Id == Shortcuts.Play.Id || Id == Shortcuts.Stop.Id;

    /// <summary>The keys it has now, or null when someone took them away.</summary>
    public KeyChord? In(EditorSettings settings) =>
        settings.Shortcuts.TryGetValue(Id, out string? kept) ? KeyChord.Read(kept) : Default;

    /// <summary>The keys as a menu or a tooltip shows them, or null for none.</summary>
    public string? Shown(EditorSettings settings) => In(settings)?.ToString();

    /// <summary>Gives it other keys, or none with null. Only what differs from the default is kept.</summary>
    public void Set(EditorSettings settings, KeyChord? keys)
    {
        if (keys == Default)
        {
            settings.Shortcuts.Remove(Id);
        }
        else
        {
            settings.Shortcuts[Id] = keys?.ToString() ?? "";
        }
    }

    /// <summary>
    /// The other shortcuts that the same keys do something for in the same place. Play and Stop can share theirs, which then
    /// do the one that can be done.
    /// </summary>
    public IEnumerable<Shortcut> Clashes(EditorSettings settings) => In(settings) is not { } keys
        ? []
        : Shortcuts.All.Where(other => other.Id != Id && !(IsSwitch && other.IsSwitch) && (other.Place & Place) != 0 && other.In(settings) == keys);
}
