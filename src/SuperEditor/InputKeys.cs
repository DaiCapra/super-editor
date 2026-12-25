using Super;

namespace SuperEditor;

/// <summary>What the editor asks of the keys. A keyboard has two of some, and either one counts.</summary>
internal static class InputKeys
{
    /// <summary>Does what the first of these keys that was pressed is for. One that does nothing now is passed over.</summary>
    public static void DoPressed(this Input input, params (Key Key, bool Works, Action Do)[] keys) =>
        keys.FirstOrDefault(key => key.Works && input.Pressed(key.Key)).Do?.Invoke();

    public static bool Ctrl(this Input input) => input.Down(Key.LeftControl) || input.Down(Key.RightControl);

    public static bool Shift(this Input input) => input.Down(Key.LeftShift) || input.Down(Key.RightShift);

    public static bool Alt(this Input input) => input.Down(Key.LeftAlt) || input.Down(Key.RightAlt);
}
