using SuperEditor.Logging;

namespace SuperEditor.Tests.Logging;

internal static class LogLines
{
    /// <summary>The lines without when they came, to compare with ones that a test writes out.</summary>
    public static IEnumerable<LogLine> Untimed(this IEnumerable<LogLine> lines) => lines.Select(Untimed);

    public static LogLine Untimed(this LogLine line) => line with { At = default };
}
