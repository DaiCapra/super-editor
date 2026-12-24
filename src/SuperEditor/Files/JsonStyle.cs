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
    /// <summary>
    /// The style around the last of <paramref name="way"/>, which holds an object and the ones it's in, outermost first,
    /// or a list alone.
    /// </summary>
    public static JsonStyle Of(string text, IReadOnlyList<JsonPlace> way)
    {
        var inside = way[^1];
        var nearest = way.Reverse().Concat(AllIn(way[0])).Where(place => place.Members.Count > 0).ToList();
        string colon = nearest.Select(place => ColonOf(text, place.Members[0])).FirstOrDefault() ?? ": ";
        string padding = nearest.Where(place => OnOneLine(text, place)).Select(place => SpaceAt(text, place.Start + 1)).FirstOrDefault() ?? " ";
        string gap = inside.Members.Count > 1
            ? SpaceAt(text, inside.Members[0].End)
            : padding.Length == 0 && colon == ":" ? string.Empty : " ";
        string step = nearest.Select(place => StepOf(text, place)).FirstOrDefault(found => found is not null) ?? "  ";

        // An object with no member on a line of its own goes one step deeper than its own line.
        string indent = MemberIndents(text, inside).LastOrDefault() ?? JsonSpace.Indent(text, inside.Start) + step;
        string lineBreak = JsonSpace.BreakAt(text, JsonSpace.LineEnd(text, 0)) ?? "\n";
        bool trailing = nearest.Where(place => !OnOneLine(text, place)).Select(place => place.Members[^1].Comma >= 0).FirstOrDefault();
        return new JsonStyle(colon, padding, gap, indent, step, lineBreak, trailing);
    }

    /// <summary>
    /// Whether an object is written on one line. It's still so when one of its values goes over several, as nothing
    /// between its own members does.
    /// </summary>
    public static bool OnOneLine(string text, JsonPlace place) =>
        Enumerable.Range(0, place.Members.Count + 1).All(i => JsonSpace.Breaks(text, place.GapStart(i), place.GapEnd(i)) == 0);

    /// <summary>What stands between a key and its value. An item of a list has neither a key nor any space there.</summary>
    private static string ColonOf(string text, JsonMember member) => text[member.KeyEnd..member.Value.Start] switch
    {
        "" or ":" => ":",
        " : " => " : ",
        _ => ": ",
    };

    private static string SpaceAt(string text, int at) => char.IsWhiteSpace(text[at]) ? " " : string.Empty;

    /// <summary>How much a step is where an object shows it, or null when it doesn't.</summary>
    private static string? StepOf(string text, JsonPlace place)
    {
        string own = JsonSpace.Indent(text, place.Start);
        string? deeper = MemberIndents(text, place).FirstOrDefault(indent => indent.Length > own.Length && indent.StartsWith(own, StringComparison.Ordinal));
        return deeper?[own.Length..];
    }

    /// <summary>What each member that starts a line is indented by.</summary>
    private static IEnumerable<string> MemberIndents(string text, JsonPlace place) => place.Members
        .Where((member, i) => JsonSpace.Breaks(text, place.GapStart(i), member.Start) > 0)
        .Select(member => JsonSpace.Indent(text, member.Start));

    /// <summary>A value and every object in it that isn't in a list, as lists are often written in a style of their own.</summary>
    private static IEnumerable<JsonPlace> AllIn(JsonPlace place) => place.Members
        .Where(member => member.Value.Members is not [{ Key: null }, ..])
        .SelectMany(member => AllIn(member.Value))
        .Prepend(place);
}
