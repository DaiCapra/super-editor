namespace SuperEditor.Files;

/// <summary>
/// Turns the text of a list into that of another list, and keeps the lines and the comments of the items that are in
/// both. An object keeps those of its keys in the same way. What's on one line is short enough to be written again.
/// </summary>
public static class JsonListText
{
    /// <summary>
    /// The new value as it's to be written where <paramref name="text"/> stands. When the two aren't both lists or both
    /// objects, that's <paramref name="json"/> itself.
    /// </summary>
    public static string Change(string text, string json) => !JsonSpace.IsLines(text) ? json : (text[0], json.TrimStart()[0]) switch
    {
        ('[', '[') => ChangeItems(text, json),
        ('{', '{') => ChangeKeys(text, json),
        _ => json,
    };

    private static string ChangeItems(string text, string json)
    {
        // Only what's between the items that are the same at the start and at the end has changed.
        string[] was = Items(text);
        string[] now = Items(json);
        int first = AlikeAtStart(was, now);
        int last = AlikeAtStart(was.Skip(first).Reverse(), now.Skip(first).Reverse());
        was = was[first..^last];
        now = now[first..^last];

        if (Moved(text, first, was, now) is { } moved)
        {
            return moved;
        }

        int both = Math.Min(was.Length, now.Length);
        for (int i = 0; i < both; i++)
        {
            text = JsonOutline.Read(text).Members[first + i].Value.Replace(text, Merged(was[i], now[i]));
        }

        for (int i = both; i < was.Length; i++)
        {
            text = JsonObjectText.Remove(text, JsonOutline.Read(text), first + both, above: false).Text;
        }

        for (int i = both; i < now.Length; i++)
        {
            text = Add(text, first + i, now[i], JsonNotes.None);
        }

        return text;
    }

    private static string[] Items(string list) => [.. JsonOutline.Read(list).Members.Select(item => item.Value.In(list))];

    private static int AlikeAtStart(IEnumerable<string> was, IEnumerable<string> now) =>
        was.Zip(now).TakeWhile(pair => JsonValues.Same(pair.First, pair.Second)).Count();

    /// <summary>The list when one item in another place is all that changed, as the rest are the same without it, or null when more did.</summary>
    /// <param name="first">Which item of the list is the first of <paramref name="was"/>.</param>
    private static string? Moved(string text, int first, string[] was, string[] now)
    {
        if (was.Length < 2 || was.Length != now.Length)
        {
            return null;
        }

        int end = first + was.Length - 1;
        return AlikeAtStart([was[^1], .. was[..^1]], now) == now.Length ? Move(text, end, first)
            : AlikeAtStart([.. was[1..], was[0]], now) == now.Length ? Move(text, first, end)
            : null;
    }

    /// <summary>The list with an item in another place. Its comments go with it, and every other line stays.</summary>
    private static string Move(string text, int from, int to)
    {
        var list = JsonOutline.Read(text);
        string without = JsonObjectText.Remove(text, list, from, above: true).Text;
        return Add(without, to, list.Members[from].Value.In(text), JsonObjectText.Notes(text, list, from));
    }

    private static string Add(string text, int index, string item, JsonNotes notes) =>
        JsonObjectText.Add(text, [JsonOutline.Read(text)], index, new JsonAddition([], item, notes));

    private static string ChangeKeys(string text, string json)
    {
        var was = JsonValues.Keys(text);
        var now = JsonValues.Keys(json);

        // One key that's called something else keeps its place and its comments.
        if (was.Except(now).ToList() is [var old] && now.Except(was).ToList() is [var called] && JsonValues.Same(JsonText.Get(text, [old]), JsonText.Get(json, [called])))
        {
            text = JsonText.Rename(text, [old], called);
        }

        foreach (string gone in JsonValues.Keys(text).Except(now))
        {
            text = JsonText.Remove(text, [gone]);
        }

        foreach (string key in now)
        {
            string value = JsonText.Get(json, [key])!;
            text = JsonText.Set(text, [key], JsonText.Get(text, [key]) is { } before ? Merged(before, value) : value, now);
        }

        return text;
    }

    /// <summary>The new value of something inside, with the lines and comments of the old one where that's written over several.</summary>
    private static string Merged(string was, string now) => JsonValues.Same(was, now) ? was : Change(was, now);
}
