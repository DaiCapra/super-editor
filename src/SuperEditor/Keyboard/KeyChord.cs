using Super;

namespace SuperEditor.Keyboard;

/// <summary>
/// A key with the ones that are held along with it, such as Ctrl+Shift+F. It's written the same way in the settings'
/// file, in the menus and in the tooltips.
/// </summary>
public readonly record struct KeyChord(Key Key, bool Ctrl = false, bool Shift = false, bool Alt = false)
{
    private const string CtrlText = "Ctrl+";
    private const string ShiftText = "Shift+";
    private const string AltText = "Alt+";

    /// <summary>Every key that can be in a shortcut, with what it's called.</summary>
    private static readonly Dictionary<Key, string> Names = Named();

    private static readonly Dictionary<string, Key> ByName = Names.ToDictionary(named => named.Value, named => named.Key, StringComparer.OrdinalIgnoreCase);

    /// <summary>Every key that can be in a shortcut.</summary>
    public static IReadOnlyCollection<Key> Keys => Names.Keys;

    /// <summary>Whether the editor keeps this key for moving through lists and fields, so that it can't be a shortcut.</summary>
    public static bool IsKept(Key key) => key is Key.Up or Key.Down or Key.Left or Key.Right or Key.Enter or Key.KeyPadEnter;

    /// <summary>Whether it writes something in a text field, or changes what's there.</summary>
    public bool Types => !Ctrl && !Alt && Key is not (>= Key.F1 and <= Key.F25);

    /// <summary>What a key is called, such as <c>Num 7</c>.</summary>
    public static string NameOf(Key key) => Names.GetValueOrDefault(key, key.ToString());

    /// <summary>The keys in a text such as <c>Ctrl+Shift+F</c>, or null when it names none that can be a shortcut.</summary>
    public static KeyChord? Read(string? text)
    {
        string rest = text ?? "";
        bool ctrl = Take(CtrlText);
        bool shift = Take(ShiftText);
        bool alt = Take(AltText);
        return ByName.TryGetValue(rest, out var key) && !IsKept(key) ? new KeyChord(key, ctrl, shift, alt) : null;

        bool Take(string held)
        {
            bool has = rest.StartsWith(held, StringComparison.OrdinalIgnoreCase);
            rest = has ? rest[held.Length..] : rest;
            return has;
        }
    }

    public override string ToString() => (Ctrl ? CtrlText : "") + (Shift ? ShiftText : "") + (Alt ? AltText : "") + NameOf(Key);

    private static Dictionary<Key, string> Named()
    {
        var names = new Dictionary<Key, string>
        {
            [Key.Space] = "Space",
            [Key.Apostrophe] = "'",
            [Key.Comma] = ",",
            [Key.Minus] = "-",
            [Key.Period] = ".",
            [Key.Slash] = "/",
            [Key.Semicolon] = ";",
            [Key.Equal] = "=",
            [Key.LeftBracket] = "[",
            [Key.Backslash] = "\\",
            [Key.RightBracket] = "]",
            [Key.GraveAccent] = "`",
            [Key.Enter] = "Enter",
            [Key.Backspace] = "Backspace",
            [Key.Insert] = "Ins",
            [Key.Delete] = "Del",
            [Key.Right] = "Right",
            [Key.Left] = "Left",
            [Key.Down] = "Down",
            [Key.Up] = "Up",
            [Key.PageUp] = "Page Up",
            [Key.PageDown] = "Page Down",
            [Key.Home] = "Home",
            [Key.End] = "End",
            [Key.Pause] = "Pause",
            [Key.KeyPadDecimal] = "Num .",
            [Key.KeyPadDivide] = "Num /",
            [Key.KeyPadMultiply] = "Num *",
            [Key.KeyPadSubtract] = "Num -",
            [Key.KeyPadAdd] = "Num +",
            [Key.KeyPadEnter] = "Num Enter",
        };
        for (int i = 0; i < 26; i++)
        {
            names[Key.A + i] = ((char)('A' + i)).ToString();
        }

        for (int i = 0; i < 10; i++)
        {
            names[Key.D0 + i] = $"{i}";
            names[Key.KeyPad0 + i] = $"Num {i}";
        }

        for (int i = 0; i < 24; i++)
        {
            names[Key.F1 + i] = $"F{i + 1}";
        }

        return names;
    }
}
