using Super;

namespace SuperEditor;

/// <summary>What the editor asks of the keys and the ticks. A keyboard has two of some keys, and either one counts.</summary>
internal static class InputKeys
{
    /// <summary>Does what the first of these keys that was pressed is for. One that does nothing now is passed over.</summary>
    public static void DoPressed(this Input input, params (Key Key, bool Works, Action Do)[] keys) =>
        keys.FirstOrDefault(key => key.Works && input.Pressed(key.Key)).Do?.Invoke();

    /// <summary>
    /// Whether this tick is one of every so many, for what's looked at a few times a second. The count is in ticks of a
    /// game that plays 60 a second or fewer. A faster one counts as many times more, so it looks no more often.
    /// </summary>
    public static bool IsEvery(this GameTime time, int ticks) => time.Tick % time.Scaled(ticks) == 0;

    /// <summary>A number of ticks as long as they take at 60 a second or fewer, in the ticks of a game that plays faster.</summary>
    public static int Scaled(this GameTime time, int ticks) => ticks * Math.Max(1, time.TicksPerSecond / 60);

    public static bool Ctrl(this Input input) => input.Down(Key.LeftControl) || input.Down(Key.RightControl);

    public static bool Shift(this Input input) => input.Down(Key.LeftShift) || input.Down(Key.RightShift);

    public static bool Alt(this Input input) => input.Down(Key.LeftAlt) || input.Down(Key.RightAlt);
}
