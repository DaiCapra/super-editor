using System.Text.RegularExpressions;

namespace SuperEditor.Files;

/// <summary>
/// Adds a member to an object in a JSON text and takes one out, together with the space, the comma and the comments
/// that go with it. Both treat the comma after a last member the same way, so that one undoes the other. A list's items
/// are its members here.
/// </summary>
internal static partial class JsonObjectText
{
    /// <summary>
    /// Adds a member to the last object of <paramref name="way"/>, in front of the one at <paramref name="next"/>, or last
    /// when that's how many there are.
    /// </summary>
    public static string Add(string text, IReadOnlyList<JsonPlace> way, int next, JsonAddition addition)
    {
        var inside = way[^1];
        var style = JsonStyle.Of(text, way);
        if (next < inside.Members.Count)
        {
            return AddBefore(text, inside, next, addition, style);
        }

        return next == 0 ? AddFirst(text, inside, addition, style) : AddLast(text, inside, addition, style);
    }

    /// <summary>
    /// Takes a member out with everything that is its own, and says what went so that it can be put back. With
    /// <paramref name="above"/>, the comments on the lines right above it are its own too.
    /// </summary>
    public static (string Text, JsonCut Cut) Remove(string text, JsonPlace inside, int index, bool above)
    {
        var members = inside.Members;
        var value = members[index].Value;
        var (start, end) = Extent(text, inside, index, above);
        string without = text.Remove(start, end - start);
        int from = inside.GapStart(index);
        string lead = text[from..start];

        // The member before a last one is the last now, and has a comma after it only if that one had: a text without
        // commas after its last members stays one. Its comma stands before everything that was cut.
        int? comma = null;
        if (index > 0 && index == members.Count - 1 && members[index].Comma < 0)
        {
            int at = members[index - 1].Comma;
            without = without.Remove(at, 1);
            comma = at - from;
            lead = lead.Remove(at - from, 1);
        }

        return (without, new JsonCut(lead, text[start..value.Start], text[value.End..end], comma));
    }

    /// <summary>
    /// Puts a member back in front of the one at <paramref name="next"/>, or last when that's how many there are, to the
    /// character. It's null when what stood around it isn't there any more.
    /// </summary>
    public static string? PutBack(string text, JsonPlace inside, int next, string json, JsonCut cut)
    {
        int from = inside.GapStart(next);
        int at = from + cut.Lead.Length;
        if (at > inside.GapEnd(next) || string.CompareOrdinal(text, from, cut.Lead, 0, cut.Lead.Length) != 0)
        {
            return null;
        }

        string back = text.Insert(at, cut.Front + json + cut.Back);
        return cut.Comma is { } comma ? back.Insert(from + comma, ",") : back;
    }

    /// <summary>
    /// The comments that are written for a member: the ones on the lines right above it and in front of it on its own,
    /// and the ones that follow it there.
    /// </summary>
    public static JsonNotes Notes(string text, JsonPlace inside, int index)
    {
        var member = inside.Members[index];
        string[] above =
        [
            .. In(StartOf(text, inside, index, above: true), member.Start),
            .. In(member.KeyEnd, member.Value.Start),
        ];
        string[] beside = [.. In(member.Value.End, JsonSpace.Tail(text, member.End, inside.GapEnd(index + 1)))];
        return new JsonNotes(above, beside.Length == 0 ? null : string.Join(' ', [.. beside[..^1].Select(JsonSpace.Closed), beside[^1]]));

        IEnumerable<string> In(int from, int to) => JsonSpace.Comments(text, from, to).Select(comment => text[comment.Start..comment.End]);
    }

    /// <summary>Adds a member in front of another and the comments that are written for that one.</summary>
    private static string AddBefore(string text, JsonPlace inside, int index, JsonAddition addition, JsonStyle style)
    {
        int start = StartOf(text, inside, index, above: true);
        int line = JsonSpace.LineStart(text, start);
        if (JsonSpace.IsBlank(text, line, start))
        {
            style = style with { Indent = JsonSpace.Indent(text, inside.Members[index].Start), Break = JsonSpace.BreakBefore(text, line) };
            return text.Insert(line, style.Indent + addition.OnItsOwnLine(style, comma: true) + style.Break);
        }

        // It shares its line with what comes before it, and so does the new one.
        return text.Insert(start, $"{addition.OnALine(style with { Indent = JsonSpace.Indent(text, start) })},{style.Gap}");
    }

    /// <summary>Adds a member to an object that has none, after any comments in it.</summary>
    private static string AddFirst(string text, JsonPlace inside, JsonAddition addition, JsonStyle style)
    {
        int close = inside.End - 1;
        var comments = JsonSpace.Comments(text, inside.Start + 1, close);
        int from = comments.Count > 0 ? comments[^1].End : inside.Start + 1;
        if (!JsonStyle.OnOneLine(text, inside))
        {
            return AddLine(text, from, addition, style);
        }

        string own = JsonSpace.Indent(text, inside.Start);
        if (addition.Opened)
        {
            return $"{text[..from]}{style.Break}{style.Indent}{addition.OnItsOwnLine(style, style.Trailing)}{style.Break}{own}{text[close..]}";
        }

        // Space that is in the empty object already says how this one is written.
        string padding = from < close ? " " : style.Padding;
        string before = comments.Count > 0 ? " " : padding;
        return text[..from] + before + addition.OnALine(style with { Indent = own }) + padding + text[close..];
    }

    /// <summary>Adds a member after the last one and the comments that follow that one on its line.</summary>
    private static string AddLast(string text, JsonPlace inside, JsonAddition addition, JsonStyle style)
    {
        var last = inside.Members[^1];
        int tail = JsonSpace.Tail(text, last.End, inside.End - 1);
        if (JsonStyle.OnOneLine(text, inside))
        {
            string member = addition.OnALine(style with { Indent = JsonSpace.Indent(text, inside.Start) });
            return text.Insert(tail, last.Comma < 0 ? $",{style.Gap}{member}" : $"{style.Gap}{member},");
        }

        string added = AddLine(text, tail, addition, style);
        return last.Comma < 0 ? added.Insert(last.Value.End, ",") : added;
    }

    /// <summary>Puts a member on a line of its own, below the line that <paramref name="after"/> is on.</summary>
    private static string AddLine(string text, int after, JsonAddition addition, JsonStyle style)
    {
        int end = JsonSpace.LineEnd(text, after);
        bool alone = JsonSpace.IsBlank(text, after, end);
        int at = alone ? end : after;
        style = style with { Break = JsonSpace.BreakAt(text, at) ?? style.Break };
        return text.Insert(at, style.Break + style.Indent + addition.OnItsOwnLine(style, style.Trailing, followed: !alone));
    }

    /// <summary>What goes when a member does: it, its comma, and the space and the comments that are its own.</summary>
    private static (int Start, int End) Extent(string text, JsonPlace inside, int index, bool above)
    {
        bool isLast = index == inside.Members.Count - 1;
        int before = EndBefore(inside, index);
        int after = inside.GapEnd(index + 1);
        int start = StartOf(text, inside, index, above);
        int end = JsonSpace.Tail(text, inside.Members[index].End, after);

        int line = JsonSpace.LineStart(text, start);
        int lineEnd = JsonSpace.LineEnd(text, end);
        if (JsonSpace.IsBlank(text, line, start) && JsonSpace.IsBlank(text, end, lineEnd))
        {
            return (line, lineEnd + (JsonSpace.BreakAt(text, lineEnd)?.Length ?? 0));
        }

        if (!isLast && JsonSpace.Breaks(text, end, after) == 0)
        {
            return (start, JsonSpace.Lead(text, end, after, above: false));
        }

        if (isLast && JsonSpace.IsBlank(text, before, start))
        {
            return (before, index == 0 && JsonSpace.IsBlank(text, end, after) ? after : end);
        }

        return (text.AsSpan(0, start).TrimEnd(" \t").Length, end);
    }

    /// <summary>Where a member starts with the comments that are written for it, as <see cref="JsonSpace.Lead"/> finds them.</summary>
    private static int StartOf(string text, JsonPlace inside, int index, bool above)
    {
        int start = inside.Members[index].Start;
        return JsonSpace.Lead(text, JsonSpace.Tail(text, EndBefore(inside, index), start), start, above);
    }

    /// <summary>Where what comes before a member ends: the member before it with its comma, or the object's opening brace.</summary>
    private static int EndBefore(JsonPlace inside, int index) => index == 0 ? inside.Start + 1 : inside.Members[index - 1].End;

    /// <summary>A text as JSON writes it. Only what JSON needs escaped is, so a name reads the same in any language.</summary>
    public static string Quoted(string text) =>
        $"\"{Escaped().Replace(text, found => found.Value is "\"" or "\\" ? $"\\{found}" : $"\\u{(int)found.Value[0]:x4}")}\"";

    /// <summary>What JSON can't have in a text as it is: its own marks, control characters, and half of a letter that needs two.</summary>
    [GeneratedRegex(@"[""\\\0-\x1f]|[\ud800-\udbff](?![\udc00-\udfff])|(?<![\ud800-\udbff])[\udc00-\udfff]")]
    private static partial Regex Escaped();
}
