namespace SuperEditor.Files;

/// <summary>
/// How a JSON text is written around one of its objects, so that what's added there looks like the rest. It's taken
/// from the object itself where that shows it, then from the objects it's in, then from the rest of the text.
/// </summary>
/// <param name="Colon">What stands between a key and its value: <c>": "</c>, <c>":"</c> or <c>" : "</c>.</param>
/// <param name="Padding">What an object on one line has inside its braces: a space or nothing.</param>
/// <param name="Gap">What follows a comma on one line: a space or nothing.</param>
/// <param name="Indent">What a member that gets a line of its own in the object starts with.</param>
/// <param name="Step">How much deeper what's in an object is indented than the object.</param>
/// <param name="Break">What ends a line.</param>
/// <param name="Trailing">
/// Whether the last member of an object over several lines has a comma after it. A text that doesn't show it gets
/// none, which every reader of JSON takes.
/// </param>
internal sealed record JsonStyle(string Colon, string Padding, string Gap, string Indent, string Step, string Break, bool Trailing)
{
    private const string DefaultStep = "  ";

    /// <summary>The style around the last of <paramref name="way"/>, which holds an object and the ones it's in, outermost first.</summary>
    public static JsonStyle Of(string text, IReadOnlyList<JsonPlace> way)
    {
        var inside = way[^1];
        var nearest = way.Reverse().Concat(AllIn(way[0])).Where(place => place.Members.Count > 0).ToList();
        string colon = nearest.Select(place => ColonOf(text, place.Members[0])).FirstOrDefault() ?? ": ";
        string padding = nearest.Where(place => OnOneLine(text, place)).Select(place => SpaceAt(text, place.Start + 1)).FirstOrDefault() ?? " ";
        string gap = inside.Members.Count > 1
            ? SpaceAt(text, inside.Members[0].End)
            : padding.Length == 0 && colon == ":" ? string.Empty : " ";
        bool trailing = nearest.Where(place => !OnOneLine(text, place)).Select(place => place.Members[^1].Comma >= 0).FirstOrDefault();
        string step = nearest.Select(place => StepOf(text, place)).FirstOrDefault(found => found is not null) ?? DefaultStep;
        string lineBreak = JsonSpace.BreakAt(text, JsonSpace.LineEnd(text, 0));
        return new JsonStyle(colon, padding, gap, IndentOf(text, inside, step), step, lineBreak.Length == 0 ? "\n" : lineBreak, trailing);
    }

    /// <summary>
    /// Whether an object is written on one line. It's still so when one of its values goes over several, as nothing
    /// between its own members does.
    /// </summary>
    public static bool OnOneLine(string text, JsonPlace place)
    {
        int last = place.Members.Count > 0 ? place.Members[^1].Value.End : place.Start + 1;
        return !MemberIndents(text, place).Any() && JsonSpace.Breaks(text, last, place.End - 1) == 0;
    }

    private static string ColonOf(string text, JsonMember member) => text[member.KeyEnd..member.Value.Start] switch
    {
        ":" => ":",
        " : " => " : ",
        _ => ": ",
    };

    private static string SpaceAt(string text, int at) => char.IsWhiteSpace(text[at]) ? " " : string.Empty;

    /// <summary>
    /// What the object's last member on a line of its own is indented by. An object with none goes one step deeper than
    /// its own line.
    /// </summary>
    private static string IndentOf(string text, JsonPlace inside, string step) =>
        MemberIndents(text, inside).LastOrDefault() ?? JsonSpace.Indent(text, inside.Start) + step;

    /// <summary>How much a step is where an object shows it, or null when it doesn't.</summary>
    private static string? StepOf(string text, JsonPlace place)
    {
        string own = JsonSpace.Indent(text, place.Start);
        string? deeper = MemberIndents(text, place).FirstOrDefault(indent => indent.Length > own.Length && indent.StartsWith(own, StringComparison.Ordinal));
        return deeper?[own.Length..];
    }

    /// <summary>What each member that starts a line is indented by.</summary>
    private static IEnumerable<string> MemberIndents(string text, JsonPlace place)
    {
        int from = place.Start + 1;
        foreach (var member in place.Members)
        {
            if (JsonSpace.Breaks(text, from, member.Start) > 0)
            {
                yield return JsonSpace.Indent(text, member.Start);
            }

            from = member.Value.End;
        }
    }

    private static IEnumerable<JsonPlace> AllIn(JsonPlace place) => place.Members.SelectMany(member => AllIn(member.Value)).Prepend(place);
}
