namespace SuperEditor.Files;

/// <summary>
/// A key that's being added to an object, with its value and the comments that go with it. It's written out for the
/// place it lands in, so that a value over several lines is indented as that place is.
/// </summary>
/// <param name="Keys">
/// The key to add. Any after the first are objects that are missing too, each inside the one before, with the value and
/// its comments in the innermost.
/// </param>
internal sealed record JsonAddition(IReadOnlyList<string> Keys, string Json, JsonNotes Notes)
{
    /// <summary>The key that's added to the object that's there.</summary>
    public string Key => Keys[0];

    /// <summary>Whether an object that has nothing else is opened over several lines for it, as it needs lines of its own.</summary>
    public bool Opened => !Notes.IsEmpty || JsonSpace.Breaks(Json, 0, Json.Length) > 0;

    /// <summary>The member with its comments over and beside it, for after <paramref name="indent"/> on a line of its own.</summary>
    /// <param name="followed">Whether something stands after it on the line all the same, such as a closing brace.</param>
    public string OnItsOwnLine(JsonStyle style, string indent, string lineBreak, bool comma, bool followed = false) =>
        Line(0, style, indent, lineBreak, comma, followed);

    /// <summary>The member with its comments round it, for a line it shares with others. Its comma isn't in it.</summary>
    public string OnALine(JsonStyle style, string indent)
    {
        string member = Member(0, style, indent, style.Break);
        return Keys.Count > 1 ? member : string.Join(' ', [.. Notes.Above.Select(JsonSpace.Closed), member, .. Beside(followed: true)]);
    }

    private IEnumerable<string> Beside(bool followed) =>
        Notes.Beside is { } beside ? [followed ? JsonSpace.Closed(beside) : beside] : [];

    /// <summary>
    /// The member for one of the keys, on lines of its own. Only the innermost has the comments.
    /// </summary>
    private string Line(int key, JsonStyle style, string indent, string lineBreak, bool comma, bool followed)
    {
        string member = Member(key, style, indent, lineBreak) + (comma ? "," : string.Empty);
        return key < Keys.Count - 1
            ? member
            : string.Join(' ', [string.Concat(Notes.Above.Select(comment => comment + lineBreak + indent)) + member, .. Beside(followed)]);
    }

    private string Member(int key, JsonStyle style, string indent, string lineBreak)
    {
        string name = JsonObjectText.Quoted(Keys[key]) + style.Colon;
        if (key == Keys.Count - 1)
        {
            return name + JsonSpace.Indented(Json, indent);
        }

        if (!Opened)
        {
            return $"{name}{{{style.Padding}{Member(key + 1, style, indent, lineBreak)}{style.Padding}}}";
        }

        string deeper = indent + style.Step;
        return $"{name}{{{lineBreak}{deeper}{Line(key + 1, style, deeper, lineBreak, style.Trailing, followed: false)}{lineBreak}{indent}}}";
    }
}
