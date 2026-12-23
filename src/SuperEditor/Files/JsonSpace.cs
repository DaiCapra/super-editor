using System.Text;

namespace SuperEditor.Files;

/// <summary>
/// What stands between the values of a JSON text: spaces, line breaks, comments and commas. It answers which line
/// something is on and which key a comment was written for. The ranges it's asked about hold none of the values.
/// </summary>
internal static class JsonSpace
{
    /// <summary>The character after a comment, which for one that runs to the end of its line is the line break.</summary>
    public static int CommentEnd(string text, int start)
    {
        if (text[start + 1] == '*')
        {
            return text.IndexOf("*/", start + 2, StringComparison.Ordinal) + 2;
        }

        return LineEnd(text, start);
    }

    /// <summary>The comments in a range, in order.</summary>
    public static List<(int Start, int End)> Comments(string text, int from, int to)
    {
        var comments = new List<(int, int)>();
        for (int at = from; at < to; at++)
        {
            if (text[at] == '/')
            {
                int end = CommentEnd(text, at);
                comments.Add((at, end));
                at = end - 1;
            }
        }

        return comments;
    }

    /// <summary>
    /// Comments with an end that something can follow on the same line. One that runs to the end of its line would hide
    /// that.
    /// </summary>
    public static string Closed(string comments)
    {
        foreach (var (start, end) in Comments(comments, 0, comments.Length))
        {
            if (comments[start + 1] == '/')
            {
                return $"{comments[..start]}/*{comments[(start + 2)..end].Replace("*/", "* /").TrimEnd()} */{comments[end..]}";
            }
        }

        return comments;
    }

    /// <summary>How many lines end in a range. A carriage return and the line feed after it end one.</summary>
    public static int Breaks(string text, int from, int to)
    {
        int breaks = 0;
        for (int at = from; at < to; at++)
        {
            if (text[at] == '\n' || (text[at] == '\r' && !(at + 1 < text.Length && text[at + 1] == '\n')))
            {
                breaks++;
            }
        }

        return breaks;
    }

    /// <summary>Whether there's nothing but space in a range.</summary>
    public static bool IsBlank(string text, int from, int to) => text.AsSpan(from, to - from).IsWhiteSpace();

    /// <summary>The first character of the line a position is on.</summary>
    public static int LineStart(string text, int at)
    {
        while (at > 0 && text[at - 1] is not ('\n' or '\r'))
        {
            at--;
        }

        return at;
    }

    /// <summary>Where the line a position is on ends: at its line break, or at the end of the text.</summary>
    public static int LineEnd(string text, int at)
    {
        while (at < text.Length && text[at] is not ('\n' or '\r'))
        {
            at++;
        }

        return at;
    }

    /// <summary>The line break at a position, or nothing when there's none.</summary>
    public static string BreakAt(string text, int at)
    {
        if (at >= text.Length || text[at] is not ('\n' or '\r'))
        {
            return string.Empty;
        }

        return text[at] == '\r' && at + 1 < text.Length && text[at + 1] == '\n' ? "\r\n" : text[at].ToString();
    }

    /// <summary>The line break that ends the line before the one that starts here.</summary>
    public static string BreakBefore(string text, int line) =>
        line > 1 && text[line - 1] == '\n' && text[line - 2] == '\r' ? "\r\n" : text[line - 1].ToString();

    /// <summary>The spaces and tabs the line a position is on starts with.</summary>
    public static string Indent(string text, int at)
    {
        int start = LineStart(text, at);
        int end = start;
        while (end < text.Length && text[end] is ' ' or '\t')
        {
            end++;
        }

        return text[start..end];
    }

    /// <summary>
    /// A value written over several lines, moved to a place that's indented by this. Its last line has its closing
    /// brace, so that says how far in it was, and every line that was at least as far in moves along.
    /// </summary>
    public static string Indented(string value, string indent)
    {
        string own = Indent(value, value.Length);
        if (own == indent || LineStart(value, value.Length) == 0)
        {
            return value;
        }

        var moved = new StringBuilder(value.Length);
        for (int at = 0; at < value.Length;)
        {
            int end = LineEnd(value, at);
            bool moves = at > 0 && end > at && string.CompareOrdinal(value, at, own, 0, own.Length) == 0;
            moved.Append(moves ? indent : string.Empty).Append(value, at + (moves ? own.Length : 0), end - at - (moves ? own.Length : 0));
            string lineBreak = BreakAt(value, end);
            moved.Append(lineBreak);
            at = end + lineBreak.Length;
        }

        return moved.ToString();
    }

    /// <summary>
    /// Where what belongs to the end of something ends: past the comments that follow it on its line. When the next
    /// member stands on that line too, the comments between them are that one's, so it's <paramref name="from"/> itself.
    /// </summary>
    /// <param name="from">The character after the thing, its comma included.</param>
    /// <param name="to">Where the next member starts, or the object's closing brace when none comes.</param>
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

        return text[to] != '}' && Breaks(text, end, to) == 0 ? from : end;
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
}
