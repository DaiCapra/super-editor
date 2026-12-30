namespace SuperEditor.Files;

/// <summary>
/// Changes one value in the text of a JSON file and leaves every other character as it was: comments, blank lines,
/// trailing commas, the order of the keys and how each line is indented. A save by the editor then shows in git as the
/// lines of the edited value and nothing else. The files are JSON with comments and trailing commas, as Super's content
/// is. See the decisions in plans/editor.md.
/// </summary>
public static class JsonText
{
    /// <summary>How much of a value a message shows.</summary>
    private const int ShownLength = 40;

    /// <summary>
    /// The value at a path of object keys from the top, such as <c>entities</c>, <c>door</c>, <c>transform</c>,
    /// <c>position</c>, as the text writes it, or null when the text has no value there. Of a key written twice in one
    /// object, it's the last. A path with no keys is the text's whole value.
    /// </summary>
    /// <exception cref="JsonTextException">The text isn't JSON.</exception>
    public static string? Get(string text, IReadOnlyList<string> path) =>
        Way(text, path).ElementAtOrDefault(path.Count)?.In(text);

    /// <summary>
    /// The text with the value at a path set to this JSON. A value that was there is replaced where it stood. One that
    /// wasn't gets a key of its own, and so does every object on the way that was missing.
    /// </summary>
    /// <param name="json">
    /// One JSON value, which goes into the text as it is here. For a new key, one over several lines is indented as the
    /// place it lands in is.
    /// </param>
    /// <param name="order">
    /// The order the keys of the object that gets a new key are written in, as a schema would have it. The new key goes
    /// before the first key already there that comes after it in this order, and otherwise last.
    /// </param>
    /// <param name="notes">The comments that are written with a new key. A key that's there keeps its own.</param>
    /// <exception cref="JsonTextException">
    /// The text or the value isn't JSON, the path has no keys, or it leads through a value that isn't an object.
    /// </exception>
    public static string Set(string text, IReadOnlyList<string> path, string json, IReadOnlyList<string>? order = null, JsonNotes? notes = null)
    {
        CheckPath(path);
        CheckValue(json);
        var way = Way(text, path);
        var place = way[^1];
        int found = way.Count - 1;
        if (found == path.Count)
        {
            return place.Replace(text, json);
        }

        if (text[place.Start] != '{')
        {
            string holder = found == 0 ? "The file" : string.Join('/', path.Take(found));
            throw new JsonTextException($"{holder} is {Shown(place.In(text))}, not an object, so {path[found]} can't be set in it.");
        }

        // A key goes in front of the first one there that comes after it in the order.
        var later = (order ?? []).SkipWhile(key => key != path[found]).Skip(1).ToHashSet<string?>(StringComparer.Ordinal);
        int next = place.Members.FindIndex(member => later.Contains(member.Key));
        var addition = new JsonAddition([.. path.Skip(found)], json, notes ?? JsonNotes.None);
        return JsonObjectText.Add(text, way, next < 0 ? place.Members.Count : next, addition);
    }

    /// <summary>
    /// The text without the key at a path and its value. A text that has no such key comes back as it was. A key written
    /// twice in one object goes both times, so that it's gone.
    /// </summary>
    /// <exception cref="JsonTextException">The text isn't JSON, or the path has no keys.</exception>
    public static string Remove(string text, IReadOnlyList<string> path)
    {
        CheckPath(path);
        while (Holder(text, path) is { } inside && inside.IndexOf(path[^1]) is >= 0 and var index)
        {
            (text, _) = JsonObjectText.Remove(text, inside, index, above: false);
        }

        return text;
    }

    /// <summary>
    /// The text without the key at a path and its value, and what went with them, which <see cref="PutBack"/> takes. With
    /// <paramref name="above"/> the comments on the lines right above the key go too.
    /// </summary>
    /// <exception cref="JsonTextException">The text isn't JSON, or it has no key at the path.</exception>
    public static (string Text, JsonCut Cut) Cut(string text, IReadOnlyList<string> path, bool above = false)
    {
        var (inside, index) = Member(text, path);
        return JsonObjectText.Remove(text, inside, index, above);
    }

    /// <summary>
    /// The text with a key that was cut out of it back where it was, to the character, or null when what stood around it
    /// isn't there any more. Changes anywhere else in the text don't matter.
    /// </summary>
    /// <param name="next">The key it stood in front of, or null when it was the last.</param>
    public static string? PutBack(string text, IReadOnlyList<string> path, string json, JsonCut cut, string? next)
    {
        CheckPath(path);
        if (Holder(text, path) is not { } inside || inside.IndexOf(path[^1]) >= 0)
        {
            return null;
        }

        int at = next is null ? inside.Members.Count : inside.IndexOf(next);
        if (at < 0 || JsonObjectText.PutBack(text, inside, at, json, cut) is not { } back)
        {
            return null;
        }

        // What's around it may have changed so that a comment or a comma now means something else than it did.
        try
        {
            var expected = inside.Members.Select(member => member.Key).ToList();
            expected.Insert(at, path[^1]);
            bool fits = Holder(back, path) is { } now && now.Members.Select(member => member.Key).SequenceEqual(expected);
            return fits && Get(back, path) == json ? back : null;
        }
        catch (JsonTextException)
        {
            return null;
        }
    }

    /// <summary>
    /// What stood in the place of a key before it was added, which <see cref="TakeOut"/> takes. It's null when taking the
    /// key out leaves the text as it was all by itself.
    /// </summary>
    /// <param name="before">The text without the key.</param>
    /// <param name="after">The text with it.</param>
    /// <exception cref="JsonTextException">The text isn't JSON, or it has no key at the path.</exception>
    public static JsonRoom? Room(string before, string after, IReadOnlyList<string> path, bool above = false)
    {
        var (inside, index) = Member(after, path);
        string left = JsonObjectText.Remove(after, inside, index, above).Text;
        return left == before ? null : new JsonRoom(In(before), In(left));

        string In(string text) => text[Holder(text, path)!.Gap(index)];
    }

    /// <summary>
    /// The text without a key that was added to it, to the character. When what's around the key has changed since, that
    /// stays as it is.
    /// </summary>
    /// <exception cref="JsonTextException">The text isn't JSON, or it has no key at the path.</exception>
    public static string TakeOut(string text, IReadOnlyList<string> path, JsonRoom? room, bool above = false)
    {
        var (inside, index) = Member(text, path);
        string left = JsonObjectText.Remove(text, inside, index, above).Text;
        var gap = Holder(left, path)!.Gap(index);
        return room is not null && left[gap] == room.Left ? left[..gap.Start] + room.Before + left[gap.End..] : left;
    }

    /// <summary>The text with the key at a path called something else. Its value, its comments and its place stay.</summary>
    /// <exception cref="JsonTextException">The text isn't JSON, or it has no key at the path.</exception>
    public static string Rename(string text, IReadOnlyList<string> path, string key)
    {
        var (inside, index) = Member(text, path);
        var member = inside.Members[index];
        return string.Concat(text.AsSpan(0, member.Start), JsonObjectText.Quoted(key), text.AsSpan(member.KeyEnd));
    }

    /// <summary>The comments that are written for the key at a path.</summary>
    /// <exception cref="JsonTextException">The text isn't JSON, or it has no key at the path.</exception>
    public static JsonNotes Notes(string text, IReadOnlyList<string> path)
    {
        var (inside, index) = Member(text, path);
        return JsonObjectText.Notes(text, inside, index);
    }

    /// <summary>
    /// One value with the texts in it changed, such as the names in <c>["door", "lever"]</c>, and everything else as it
    /// was. <paramref name="change"/> gives the new text, or null to leave one. Keys aren't asked about.
    /// </summary>
    /// <exception cref="JsonTextException">The value isn't JSON.</exception>
    public static string ChangeTexts(string json, Func<string, string?> change)
    {
        foreach (var place in Texts(JsonOutline.Read(json)).Reverse())
        {
            if (change(place.Said!) is { } changed)
            {
                json = place.Replace(json, JsonObjectText.Quoted(changed));
            }
        }

        return json;

        static IEnumerable<JsonPlace> Texts(JsonPlace value) =>
            value.Said is null ? value.Members.SelectMany(member => Texts(member.Value)) : [value];
    }

    /// <summary>The object that has the key at a path, and which of its members that is.</summary>
    private static (JsonPlace Inside, int Index) Member(string text, IReadOnlyList<string> path)
    {
        CheckPath(path);
        return Holder(text, path) is { } inside && inside.IndexOf(path[^1]) is >= 0 and var index
            ? (inside, index)
            : throw new JsonTextException($"There's nothing at {string.Join('/', path)}.");
    }

    /// <summary>The spaces and tabs that the line a path's value starts on starts with.</summary>
    public static string IndentOf(string text, IReadOnlyList<string> path)
    {
        CheckPath(path);
        return JsonSpace.Indent(text, Way(text, path)[^1].Start);
    }

    /// <summary>The value that has the last key of a path in it, or would have it, or null when the text has none there.</summary>
    private static JsonPlace? Holder(string text, IReadOnlyList<string> path) => Way(text, path).ElementAtOrDefault(path.Count - 1);

    /// <summary>The text's whole value and the ones a path leads to from there, as far as the text has them.</summary>
    private static List<JsonPlace> Way(string text, IReadOnlyList<string> path)
    {
        List<JsonPlace> way = [JsonOutline.Read(text)];
        while (way.Count <= path.Count && way[^1].IndexOf(path[way.Count - 1]) is >= 0 and var index)
        {
            way.Add(way[^1].Members[index].Value);
        }

        return way;
    }

    private static void CheckPath(IReadOnlyList<string> path)
    {
        if (path.Count == 0)
        {
            throw new JsonTextException("The path to a value needs at least one key, such as entities/door.");
        }
    }

    /// <summary>
    /// Checks that this is one value and nothing else. A comment after it would hide the comma that follows it in the
    /// text, so there can't be one, though there can be comments inside it.
    /// </summary>
    private static void CheckValue(string json)
    {
        try
        {
            if (JsonOutline.Read(json).In(json) == json.Trim())
            {
                return;
            }
        }
        catch (JsonTextException)
        {
            // The message about a line of a file says little about one value, so it gets its own below.
        }

        string shown = string.IsNullOrWhiteSpace(json) ? "Nothing" : Shown(json);
        throw new JsonTextException($"{shown} isn't a JSON value. One is written like 4, \"stone\", true, [1, 0, 2] or {{}}.");
    }

    /// <summary>A value as a message shows it: on one line, and cut short when it's long.</summary>
    private static string Shown(string json)
    {
        string line = string.Join(' ', json.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length <= ShownLength ? line : line[..ShownLength] + "...";
    }
}

/// <summary>Thrown when a text can't be changed as asked, such as a path that leads through a value that isn't an object.</summary>
public sealed class JsonTextException(string message) : Exception(message);
