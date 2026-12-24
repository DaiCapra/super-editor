using Super;

namespace SuperEditor;

/// <summary>The keys that a keyboard has two of. Either one counts.</summary>
internal static class InputKeys
{
    public static bool Ctrl(this Input input) => input.Down(Key.LeftControl) || input.Down(Key.RightControl);

    public static bool Shift(this Input input) => input.Down(Key.LeftShift) || input.Down(Key.RightShift);

    public static bool Alt(this Input input) => input.Down(Key.LeftAlt) || input.Down(Key.RightAlt);
}
