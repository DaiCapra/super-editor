using System.Text.RegularExpressions;

namespace SuperEditor.Files;

/// <summary>
/// What stands between the values of a JSON text: spaces, line breaks, comments and commas. It answers which line
/// something is on and which key a comment was written for. The ranges it's asked about hold none of the values.
/// </summary>
internal static partial class JsonSpace
{
    /// <summary>A comment: to the end of its line, or between its two marks.</summary>
    private const string Comment = @"//[^\r\n]*|/\*.*?\*/";

    /// <summary>The comments in a range, in order.</summary>
    public static List<(int Start, int End)> Comments(string text, int from, int to) =>
        [.. AnyComment().Matches(text[from..to]).Select(found => (from + found.Index, from + found.Index + found.Length))];

    /// <summary>Where the comma after a value is, past any space and comments, or -1 when something else comes next.</summary>
    public static int CommaAfter(string text, int at) =>
        text.AsSpan(at) is [',', ..] ? at // Nearly always so, and much faster than a match.
        : ToComma().Match(text, at) is { Success: true } found ? found.Index + found.Length - 1 : -1;

    /// <summary>
    /// Comments with an end that something can follow on the same line. One that runs to the end of its line would hide
    /// that.
    /// </summary>
    public static string Closed(string comments) => AnyComment().Replace(
        comments,
        found => found.Value[1] == '/' ? $"/*{found.Value[2..].Replace("*/", "* /").TrimEnd()} */" : found.Value);

    /// <summary>How many lines end in a range. A carriage return and the line feed after it end one.</summary>
    public static int Breaks(string text, int from, int to) =>
        Enumerable.Range(from, to - from).Count(at => text[at] == '\n' || (text[at] == '\r' && BreakAt(text, at) != "\r\n"));

    /// <summary>Whether a value is written over several lines.</summary>
    public static bool IsLines(string json) => Breaks(json, 0, json.Length) > 0;

    /// <summary>Whether there's nothing but space in a range.</summary>
    public static bool IsBlank(string text, int from, int to) => text.AsSpan(from, to - from).IsWhiteSpace();

    /// <summary>The first character of the line a position is on.</summary>
    public static int LineStart(string text, int at) => text.AsSpan(0, at).LastIndexOfAny('\n', '\r') + 1;

    /// <summary>Where the line a position is on ends: at its line break, or at the end of the text.</summary>
    public static int LineEnd(string text, int at) => text.IndexOfAny(['\n', '\r'], at) is >= 0 and var end ? end : text.Length;

    /// <summary>The line break at a position, or null when there's none.</summary>
    public static string? BreakAt(string text, int at) => text.AsSpan(at) switch
    {
        ['\r', '\n', ..] => "\r\n",
        ['\r', ..] => "\r",
        ['\n', ..] => "\n",
        _ => null,
    };

    /// <summary>The line break that ends the line before the one that starts here.</summary>
    public static string BreakBefore(string text, int line) => text.AsSpan(0, line).EndsWith("\r\n") ? "\r\n" : text[line - 1].ToString();

    /// <summary>The spaces and tabs the line a position is on starts with.</summary>
    public static string Indent(string text, int at)
    {
        var line = text.AsSpan(LineStart(text, at));
        return line[..^line.TrimStart(" \t").Length].ToString();
    }

    /// <summary>
    /// A value written over several lines, moved to a place that's indented by this. Its last line has its closing
    /// brace, so that says how far in it was, and every line that was at least as far in moves along.
    /// </summary>
    public static string Indented(string value, string indent)
    {
        string own = Regex.Escape(Indent(value, value.Length));
        return Regex.Replace(value, $@"(?<=[\r\n])(?=[^\r\n]){own}", indent);
    }

    /// <summary>
    /// Where what belongs to the end of something ends: past the comments that follow it on its line. When the next
    /// member stands on that line too, the comments between them are that one's, so it's <paramref name="from"/> itself.
    /// </summary>
    /// <param name="from">The character after the thing, its comma included.</param>
    /// <param name="to">Where the next member starts, or the closing brace when none comes.</param>
    public static int Tail(string text, int from, int to)
    {
        int end = from;
        foreach (var comment in Comments(text, from, to))
        {
            if (Breaks(text, end, comment.Start) > 0)
            {
                break;
            }

            end = comment.End;
        }

        return text[to] is not ('}' or ']') && Breaks(text, end, to) == 0 ? from : end;
    }

    /// <summary>
    /// Where what belongs to a member starts: at the comments in front of it on its line, and with
    /// <paramref name="above"/> also at the ones on the lines right above it, up to a blank line.
    /// </summary>
    /// <param name="from">Where what came before the member ends, its own comments included.</param>
    /// <param name="start">The member's own start.</param>
    public static int Lead(string text, int from, int start, bool above)
    {
        var comments = Comments(text, from, start);
        for (int i = comments.Count - 1; i >= 0 && Breaks(text, comments[i].End, start) <= (above ? 1 : 0); i--)
        {
            start = comments[i].Start;
        }

        return start;
    }

    [GeneratedRegex(Comment, RegexOptions.Singleline)]
    private static partial Regex AnyComment();

    /// <summary>Atomic, so that a value with no comma after it isn't given one from behind a later comment.</summary>
    [GeneratedRegex($@"\G(?>(?:\s|{Comment})*),", RegexOptions.Singleline)]
    private static partial Regex ToComma();
}
