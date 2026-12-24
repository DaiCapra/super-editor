using System.Globalization;
using System.Text;
using SuperEditor.Commands;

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
        if (!IsLines(text) || text[0] != '[' || json.TrimStart()[0] != '[')
        {
            return json;
        }

        var places = JsonOutline.Items(text);
        string[] was = [.. places.Select(item => text[item.Start..item.End])];
        string[] now = [.. JsonOutline.Items(json).Select(item => json[item.Start..item.End])];

        // Only what's between the items that are the same at the start and at the end has changed.
        int least = Math.Min(was.Length, now.Length);
        int first = 0;
        while (first < least && JsonValues.Same(was[first], now[first]))
        {
            first++;
        }

        int last = 0;
        while (last < least - first && JsonValues.Same(was[^(last + 1)], now[^(last + 1)]))
        {
            last++;
        }

        if (Moved(was, now, first, was.Length - last) is { } move)
        {
            return Move(text, places, move.From, move.To);
        }

        // An object's members are what JsonText changes with all that's round them, so the list is one for a while.
        string members = AsObject(text, places);
        int wasEnd = was.Length - last;
        int nowEnd = now.Length - last;
        int both = Math.Min(wasEnd, nowEnd);
        for (int i = first; i < both; i++)
        {
            members = JsonText.Set(members, [Key(i)], Merged(was[i], now[i]));
        }

        for (int i = both; i < wasEnd; i++)
        {
            members = JsonText.Remove(members, [Key(i)]);
        }

        string[] added = [.. Enumerable.Range(both, Math.Max(nowEnd - both, 0)).Select(i => "new " + Key(i))];
        string[] order = [.. added, .. Enumerable.Range(wasEnd, last).Select(Key)];
        for (int i = 0; i < added.Length; i++)
        {
            members = JsonText.Set(members, [added[i]], now[both + i], order);
        }

        return AsList(members);
    }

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
    private static string Move(string text, IReadOnlyList<(int Start, int End)> places, int from, int to)
    {
        string members = AsObject(text, places);
        var notes = JsonText.Notes(members, [Key(from)]);
        string item = JsonText.Get(members, [Key(from)])!;

        // The item that's to come after it, once it's out of its old place.
        int next = to < from ? to : to + 1;
        string without = JsonText.Cut(members, [Key(from)], above: true).Text;
        return AsList(JsonText.Set(without, ["moved"], item, ["moved", .. Enumerable.Range(next, places.Count - next).Select(Key)], notes));
    }

    /// <summary>The new value of something in the list, with the lines and comments of the old one where that's written over several.</summary>
    private static string Merged(string was, string now)
    {
        if (JsonValues.Same(was, now) || !IsLines(was) || !JsonValues.IsObject(was) || !JsonValues.IsObject(now))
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

    private static bool IsLines(string text) => JsonSpace.Breaks(text, 0, text.Length) > 0;

    private static string Key(int index) => index.ToString(CultureInfo.InvariantCulture);

    /// <summary>The list as an object whose keys are the items' places.</summary>
    private static string AsObject(string text, IReadOnlyList<(int Start, int End)> items)
    {
        var made = new StringBuilder("{");
        int at = 1;
        for (int i = 0; i < items.Count; i++)
        {
            made.Append(text, at, items[i].Start - at).Append('"').Append(Key(i)).Append("\":").Append(text, items[i].Start, items[i].End - items[i].Start);
            at = items[i].End;
        }

        return made.Append(text, at, text.Length - 1 - at).Append('}').ToString();
    }

    private static string AsList(string text)
    {
        var made = new StringBuilder("[");
        int at = 1;
        foreach (var member in JsonOutline.Read(text).Members)
        {
            made.Append(text, at, member.Start - at).Append(text, member.Value.Start, member.Value.End - member.Value.Start);
            at = member.Value.End;
        }

        return made.Append(text, at, text.Length - 1 - at).Append(']').ToString();
    }
}
