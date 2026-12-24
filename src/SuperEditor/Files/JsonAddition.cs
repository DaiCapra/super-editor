namespace SuperEditor.Files;

/// <summary>
/// A key that's being added to an object, or an item to a list, with its value and the comments that go with it. It's
/// written out for the place it lands in, so that a value over several lines is indented as that place is.
/// </summary>
/// <param name="Keys">
/// The key to add. Any after the first are objects that are missing too, each inside the one before, with the value and
/// its comments in the innermost. An item of a list has none.
/// </param>
internal sealed record JsonAddition(IReadOnlyList<string> Keys, string Json, JsonNotes Notes)
{
    /// <summary>Whether an object that has nothing else is opened over several lines for it, as it needs lines of its own.</summary>
    public bool Opened => !Notes.IsEmpty || JsonSpace.IsLines(Json);

    /// <summary>What goes in the object that the first key is for, or null when that key has the value itself.</summary>
    private JsonAddition? Inner => Keys.Count > 1 ? this with { Keys = [.. Keys.Skip(1)] } : null;

    /// <summary>The member with its comments over and beside it, for after the style's indent on a line of its own.</summary>
    /// <param name="followed">Whether something stands after it on the line all the same, such as a closing brace.</param>
    public string OnItsOwnLine(JsonStyle style, bool comma, bool followed = false)
    {
        string member = Member(style) + (comma ? "," : string.Empty);
        return Inner is null
            ? string.Join(' ', [string.Concat(Notes.Above.Select(comment => comment + style.Break + style.Indent)) + member, .. Beside(followed)])
            : member;
    }

    /// <summary>The member with its comments round it, for a line it shares with others, which starts with the style's indent. Its comma isn't in it.</summary>
    public string OnALine(JsonStyle style) =>
        Inner is null ? string.Join(' ', [.. Notes.Above.Select(JsonSpace.Closed), Member(style), .. Beside(followed: true)]) : Member(style);

    private IEnumerable<string> Beside(bool followed) =>
        Notes.Beside is { } beside ? [followed ? JsonSpace.Closed(beside) : beside] : [];

    private string Member(JsonStyle style)
    {
        string name = Keys.Count > 0 ? JsonObjectText.Quoted(Keys[0]) + style.Colon : string.Empty;
        if (Inner is not { } inner)
        {
            return name + JsonSpace.Indented(Json, style.Indent);
        }

        if (!Opened)
        {
            return $"{name}{{{style.Padding}{inner.OnALine(style)}{style.Padding}}}";
        }

        var deeper = style with { Indent = style.Indent + style.Step };
        return $"{name}{{{style.Break}{deeper.Indent}{inner.OnItsOwnLine(deeper, style.Trailing)}{style.Break}{style.Indent}}}";
    }
}
