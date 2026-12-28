using Super;

namespace SuperEditor.Keyboard;

/// <summary>What Windows calls the keys, for asking it about one that another window gets.</summary>
public static class WindowsKeys
{
    public const int Shift = 0x10;
    public const int Ctrl = 0x11;
    public const int Alt = 0x12;

    /// <summary>Has Windows turn a place on the keyboard into the key that the person's layout has there.</summary>
    private const uint FromPlace = 1;

    /// <summary>
    /// The rows of a US keyboard, each with the number that a keyboard sends for its first key. The rest count on from there.
    /// </summary>
    private static readonly (uint First, Key[] Keys)[] Rows =
    [
        (0x02, [Key.D1, Key.D2, Key.D3, Key.D4, Key.D5, Key.D6, Key.D7, Key.D8, Key.D9, Key.D0, Key.Minus, Key.Equal, Key.Backspace]),
        (0x10, [Key.Q, Key.W, Key.E, Key.R, Key.T, Key.Y, Key.U, Key.I, Key.O, Key.P, Key.LeftBracket, Key.RightBracket]),
        (0x1E, [Key.A, Key.S, Key.D, Key.F, Key.G, Key.H, Key.J, Key.K, Key.L, Key.Semicolon, Key.Apostrophe, Key.GraveAccent]),
        (0x2B, [Key.Backslash, Key.Z, Key.X, Key.C, Key.V, Key.B, Key.N, Key.M, Key.Comma, Key.Period, Key.Slash]),
    ];

    /// <summary>The number Windows has for a key, or zero when it has none.</summary>
    public static int Of(Key key) => key switch
    {
        >= Key.F1 and <= Key.F24 => 0x70 + (key - Key.F1),
        >= Key.KeyPad0 and <= Key.KeyPad9 => 0x60 + (key - Key.KeyPad0),
        Key.KeyPadMultiply => 0x6A,
        Key.KeyPadAdd => 0x6B,
        Key.KeyPadSubtract => 0x6D,
        Key.KeyPadDecimal => 0x6E,
        Key.KeyPadDivide => 0x6F,
        Key.Space => 0x20,
        Key.PageUp => 0x21,
        Key.PageDown => 0x22,
        Key.End => 0x23,
        Key.Home => 0x24,
        Key.Insert => 0x2D,
        Key.Delete => 0x2E,
        Key.Pause => 0x13,
        _ => AtPlace(key),
    };

    /// <summary>Super's keys go by where they are, and Windows' by what's on them.</summary>
    private static int AtPlace(Key key)
    {
        foreach (var (first, keys) in Rows)
        {
            if (Array.IndexOf(keys, key) is var index and >= 0)
            {
                return (int)WindowsApi.MapVirtualKeyW(first + (uint)index, FromPlace);
            }
        }

        return 0;
    }
}
