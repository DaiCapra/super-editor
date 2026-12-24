namespace SuperEditor.Files;

/// <summary>
/// Turns the text of a list into that of another list, and keeps the lines and the comments of the items that are in
/// both. A list on one line is short enough to be written again.
/// </summary>
public static class JsonListText
{
    /// <summary>
    /// The new value as it's to be written where <paramref name="text"/> stands. When one of the two is no list, that's
    /// <paramref name="json"/> itself.
    /// </summary>
    public static string Change(string text, string json)
    {
        if (!JsonSpace.IsLines(text) || text[0] != '[' || json.TrimStart()[0] != '[')
        {
            return json;
        }

        // Only what's between the items that are the same at the start and at the end has changed.
        string[] was = Items(text);
        string[] now = Items(json);
        int first = AlikeAtStart(was, now);
        int last = AlikeAtStart(was.Skip(first).Reverse(), now.Skip(first).Reverse());
        int wasEnd = was.Length - last;
        int nowEnd = now.Length - last;
        if (Moved(was, now, first, wasEnd) is { } move)
        {
            return Move(text, move.From, move.To);
        }

        int both = Math.Min(wasEnd, nowEnd);
        for (int i = first; i < both; i++)
        {
            text = JsonOutline.Read(text).Members[i].Value.Replace(text, Merged(was[i], now[i]));
        }

        for (int i = both; i < wasEnd; i++)
        {
            text = JsonObjectText.Remove(text, JsonOutline.Read(text), both, above: false).Text;
        }

        for (int i = both; i < nowEnd; i++)
        {
            text = Add(text, i, now[i], JsonNotes.None);
        }

        return text;
    }

    private static string[] Items(string list) => [.. JsonOutline.Read(list).Members.Select(item => item.Value.In(list))];

    private static int AlikeAtStart(IEnumerable<string> was, IEnumerable<string> now) =>
        was.Zip(now).TakeWhile(pair => JsonValues.Same(pair.First, pair.Second)).Count();

    /// <summary>Where one item went when that's all that changed, or null when it's not.</summary>
    /// <param name="first">The first item that's another one now.</param>
    /// <param name="end">The one after the last that is.</param>
    private static (int From, int To)? Moved(string[] was, string[] now, int first, int end)
    {
        if (was.Length != now.Length || end - first < 2)
        {
            return null;
        }

        return Is(end - 1, first) ? (end - 1, first) : Is(first, end - 1) ? (first, end - 1) : null;

        bool Is(int from, int to)
        {
            var moved = was.ToList();
            moved.RemoveAt(from);
            moved.Insert(to, was[from]);
            return Enumerable.Range(first, end - first).All(i => JsonValues.Same(moved[i], now[i]));
        }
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

    /// <summary>The new value of something in the list, with the lines and comments of the old one where that's written over several.</summary>
    private static string Merged(string was, string now)
    {
        if (JsonValues.Same(was, now) || !JsonSpace.IsLines(was) || !JsonValues.IsObject(was) || !JsonValues.IsObject(now))
        {
            return JsonValues.Same(was, now) ? was : Change(was, now);
        }

        var keys = JsonValues.Keys(now);
        foreach (string gone in JsonValues.Keys(was).Except(keys))
        {
            was = JsonText.Remove(was, [gone]);
        }

        foreach (string key in keys)
        {
            string value = JsonText.Get(now, [key])!;
            was = JsonText.Set(was, [key], JsonText.Get(was, [key]) is { } old ? Merged(old, value) : value, keys);
        }

        return was;
    }
}
