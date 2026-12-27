using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Records;
using static System.FormattableString;

namespace SuperEditor.Forms;

/// <summary>One field of a form, or one value inside a field that's written as a whole.</summary>
/// <param name="Path">What a command calls it, such as <c>healing.amount</c>. A part of a field has a path of the form's own, such as <c>tags[1]</c>.</param>
/// <param name="Label">What a person reads, such as <c>Amount</c>.</param>
/// <param name="Set">The value the file has for it, or null when it has none and the default holds.</param>
/// <param name="Required">Whether it has to be there, as it has no default.</param>
/// <param name="Part">What it's a part of when no command can name it, or null when one can.</param>
public sealed record FormField(string Path, string Label, FieldSchema Schema, JsonElement? Set, bool Required, FieldPart? Part = null)
{
    /// <summary>Whether it's one field of several things that have different values for it, so there's none to show.</summary>
    public bool Mixed { get; init; }

    /// <summary>What it's a field of when that isn't what the form is of, such as a record that one there names. A part goes by its holder.</summary>
    public FieldTarget? Of { get; init; }

    /// <summary>The same for a part too.</summary>
    public FieldTarget? Target => Part?.Holder.Target ?? Of;

    /// <summary>The path a command knows it by, in what it's a field of.</summary>
    public string Named => Target is { } target ? Path[target.Prefix.Length..] : Path;

    /// <summary>What it is: the file's value or else the default. It's null when there's neither, or no single one.</summary>
    public JsonElement? Value => Mixed ? null : Set ?? Schema.Default;

    /// <summary>Whether it is null, or nothing at all.</summary>
    public bool IsNull => Value is null or { ValueKind: JsonValueKind.Null };

    /// <summary>Whether there's nothing in it to show. Until a list or a dictionary has something in it, all it has is a button to add that.</summary>
    public bool IsEmpty => Schema is { IsVector: false, Items: not null } or { Entries: not null } ? Count == 0 : IsNull;

    /// <summary>How many items it has as a list, or entries as a dictionary.</summary>
    public int Count => Value switch
    {
        { ValueKind: JsonValueKind.Array } list => list.GetArrayLength(),
        { ValueKind: JsonValueKind.Object } entries when Schema.Entries is not null => entries.GetPropertyCount(),
        _ => 0,
    };

    /// <summary>Whether it's an item of a list, which is known by its place and has no name.</summary>
    public bool IsItem => Part is { Key: null };

    /// <summary>Whether it's what a dictionary has under a key, which a person gave it and can change.</summary>
    public bool IsEntry => Part is { Key: not null, Holder.Schema.Entries: not null };

    /// <summary>Whether it has to be set and isn't.</summary>
    public bool IsMissing => Required && Set is null && !Mixed;

    /// <summary>What the schema says about it in words, or null when that's nothing.</summary>
    public string? About
    {
        get
        {
            string unit = Schema.Unit is { } measured ? " " + measured : "";
            string? limits = (Schema.Minimum, Schema.Maximum) switch
            {
                ({ } least, { } most) => Invariant($"From {least} to {most}{unit}."),
                ({ } least, null) => Invariant($"At least {least}{unit}."),
                (null, { } most) => Invariant($"At most {most}{unit}."),
                _ => null,
            };
            string? normal = Schema.Default is { ValueKind: not JsonValueKind.Null } value ? $"Default: {JsonValues.OneLine(value)}" : null;
            string about = string.Join('\n', new[] { Schema.Description, limits, normal }.OfType<string>());
            return about.Length > 0 ? about : null;
        }
    }

    /// <summary>The path of the row it's on, which is where what's wrong with it is said. The numbers of a vector share one, and so do a key and its value.</summary>
    public string Row
    {
        get => field ?? (Part is { Holder: { Schema.IsVector: true } holder } ? holder.Path : Path);
        init;
    }

    /// <summary>The value at a place in this field's list or vector, as a field of its own.</summary>
    public FormField Item(int index, string path, string label)
    {
        var part = new FieldPart(this, null, index);
        return new(path, label, Schema.Items!, part.In(Value), Required: false, part);
    }

    /// <summary>The item at a place in this field's list, or the one that would come next for as many as it has.</summary>
    public FormField Item(int index) => Item(index, $"{Path}[{index}]", $"{Label} {index + 1}");

    /// <summary>A field of the object this is, when that's an item of a list or in one, or what this has under a key as a dictionary.</summary>
    public FormField Inside(string name)
    {
        var schema = Schema.Field(name)!;
        var part = new FieldPart(this, name);
        return new($"{Path}.{name}", Schema.Entries is null ? FieldForm.LabelOf(name, schema) : name, schema, part.In(Value), Schema.Requires(name), part);
    }

    /// <summary>
    /// Whether two are the same field with the same value. A file that's read again gives the same values as other
    /// objects, and only the fields whose text changed are to be built again.
    /// </summary>
    public bool Equals(FormField? other) => other is not null
        && Path == other.Path
        && Label == other.Label
        && ReferenceEquals(Schema, other.Schema)
        && Required == other.Required
        && Mixed == other.Mixed
        && Target == other.Target
        && Set?.GetRawText() == other.Set?.GetRawText();

    public override int GetHashCode() => Path.GetHashCode(StringComparison.Ordinal);
}

/// <summary>Something other than what a form is of, whose fields show in that form too.</summary>
/// <param name="Shown">What it is to the <see cref="IFormSubject"/>.</param>
/// <param name="Prefix">What the paths of its fields start with, so they're no other field's.</param>
public sealed record FieldTarget(object Shown, string Prefix);

/// <summary>
/// Where a value is in a field that's only ever written whole: an item of a list, a number of a vector, an entry of a
/// dictionary, or a field of an object in one of those. Commands name nothing by its position, so an edit of a part is
/// one of what holds it.
/// </summary>
/// <param name="Holder">What it's in. That can be a part of something itself.</param>
/// <param name="Key">The name it has in an object, or null in a list.</param>
/// <param name="Index">Which one it is in a list.</param>
public sealed record FieldPart(FormField Holder, string? Key, int Index = 0)
{
    /// <summary>Whether it's the key itself and not what's under it. Its value is all of the holder, as another key changes that.</summary>
    public bool IsKey { get; init; }

    /// <summary>The part's own value in this value of its holder, or null when that has none.</summary>
    public JsonElement? In(JsonElement? whole) => IsKey ? whole : (whole, Key) switch
    {
        ({ ValueKind: JsonValueKind.Object } holder, { } key) => holder.TryGetProperty(key, out var value) ? value : null,
        ({ ValueKind: JsonValueKind.Array } holder, null) => Index < holder.GetArrayLength() ? holder[Index] : null,
        _ => null,
    };

    /// <summary>
    /// The holder's value with this for the part, or without the part for null. It's null when the part has no place
    /// there any more.
    /// </summary>
    public string? With(JsonElement? whole, string? json)
    {
        if (Key is not null)
        {
            return IsKey ? json : InObject(whole, Key, json);
        }

        var items = ItemsOf(whole);
        string[] put = json is null ? [] : [json];
        return Index < items.Count + put.Length ? JsonValues.List([.. items.Take(Index), .. put, .. items.Skip(Index + 1)]) : null;
    }

    /// <summary>The items of a list as JSON, or none for anything else.</summary>
    internal static List<string> ItemsOf(JsonElement? whole) =>
        whole is { ValueKind: JsonValueKind.Array } list ? [.. list.EnumerateArray().Select(JsonValues.Spaced)] : [];

    private string? InObject(JsonElement? whole, string key, string? json)
    {
        // A dictionary that isn't there yet comes with its first entry.
        if (whole is not { ValueKind: JsonValueKind.Object } && Holder.Schema.Entries is null)
        {
            return null;
        }

        List<(string Name, string Json)> members = whole is { ValueKind: JsonValueKind.Object } holder
            ? [.. holder.EnumerateObject().Select(member => (member.Name, JsonValues.Spaced(member.Value)))]
            : [];
        int at = members.FindIndex(member => member.Name == key);
        if (at >= 0)
        {
            members.RemoveAt(at);
        }
        else
        {
            // A new one goes where the schema has it among the others.
            var later = Holder.Schema.Names.SkipWhile(name => name != key).ToHashSet(StringComparer.Ordinal);
            at = members.FindIndex(member => later.Contains(member.Name));
        }

        if (json is not null)
        {
            members.Insert(at < 0 ? members.Count : at, (key, json));
        }

        return JsonValues.Object(members);
    }
}

/// <summary>What a typed text means for a field: the JSON it becomes, or what's wrong with it. With neither, it's no edit.</summary>
public readonly record struct TypedValue(string? Json, string? Problem = null);
