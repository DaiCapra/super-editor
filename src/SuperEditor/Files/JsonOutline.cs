using System.Text;
using System.Text.Json;

namespace SuperEditor.Files;

/// <summary>
/// One value in a JSON text: the character it starts at, the one after its last, and what's in it in the order the text
/// has it. That's the members of an object, or the items of a list as members without a key. Every other value has no
/// <see cref="Members"/>.
/// </summary>
/// <param name="Said">What it says when it's a text, or null for any other value and for a text whose escapes spell none.</param>
internal sealed record JsonPlace(int Start, int End, List<JsonMember> Members, string? Said)
{
    /// <summary>
    /// Which member has this key, or -1 when none has. When a key is written twice it's the last one, as it is for
    /// everything that reads these files with <c>System.Text.Json</c>.
    /// </summary>
    public int IndexOf(string key) => Members.FindLastIndex(member => member.Key == key);

    /// <summary>
    /// The space in front of a member, with the commas and comments in it, or for the number of members the space after
    /// the last. It starts where the value of the member before ends.
    /// </summary>
    public Range Gap(int index) => GapStart(index)..GapEnd(index);

    /// <summary>Where the value of the member before this one ends, or the opening brace when it's the first.</summary>
    public int GapStart(int index) => index == 0 ? Start + 1 : Members[index - 1].Value.End;

    /// <summary>Where a member starts, or for the number of members, where the closing brace is.</summary>
    public int GapEnd(int index) => index < Members.Count ? Members[index].Start : End - 1;

    /// <summary>The value as the text writes it.</summary>
    public string In(string text) => text[Start..End];

    /// <summary>The text with another value in the place of this one.</summary>
    public string Replace(string text, string json) => string.Concat(text.AsSpan(0, Start), json, text.AsSpan(End));
}

/// <summary>
/// One key of an object with its value, from the key's opening quote on, or one item of a list, which has no key.
/// <paramref name="Comma"/> is where the comma after it stands, or -1 when it has none.
/// </summary>
internal sealed record JsonMember(string? Key, int Start, int KeyEnd, JsonPlace Value, int Comma)
{
    /// <summary>The character after everything that belongs to the member's own JSON, which its comma does.</summary>
    public int End => Comma >= 0 ? Comma + 1 : Value.End;
}

/// <summary>
/// Finds where every value of a JSON text stands, so the text can be changed in one place without being written again.
/// It reads the same JSON the scene reader does, with comments and trailing commas.
/// </summary>
internal static class JsonOutline
{
    /// <summary>The text's one value. A text that isn't JSON throws <see cref="JsonTextException"/> with the line that's wrong.</summary>
    public static JsonPlace Read(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new JsonTextException("The text is empty. A JSON file with nothing in it yet is written {}.");
        }

        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(text), JsonFiles.ReaderOptions);
        try
        {
            reader.Read();
            var top = ReadValue(ref reader, text, new Characters(text));

            // Anything after the value is a mistake, and reading on is what finds it.
            reader.Read();
            return top;
        }
        catch (JsonException e)
        {
            throw new JsonTextException($"Line {(e.LineNumber ?? 0) + 1} isn't valid JSON: {JsonFiles.Problem(e)}");
        }
    }

    /// <summary>Reads one value, with the reader on its first token.</summary>
    private static JsonPlace ReadValue(ref Utf8JsonReader reader, string text, Characters characters)
    {
        int start = characters.At(reader.TokenStartIndex);
        string? said = reader.TokenType == JsonTokenType.String ? Spelled(ref reader) : null;
        List<JsonMember> members = [];
        if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
        {
            while (reader.Read() && reader.TokenType is not (JsonTokenType.EndObject or JsonTokenType.EndArray))
            {
                string? key = null;
                int memberStart = characters.At(reader.TokenStartIndex);
                int keyEnd = memberStart;
                if (reader.TokenType == JsonTokenType.PropertyName)
                {
                    // A key whose escapes spell no text is known by how it's written.
                    key = Spelled(ref reader) ?? Encoding.UTF8.GetString(reader.ValueSpan);
                    keyEnd = characters.At(TokenEnd(ref reader));
                    reader.Read();
                }

                var value = ReadValue(ref reader, text, characters);
                members.Add(new JsonMember(key, memberStart, keyEnd, value, CommaAfter(text, value.End)));
            }
        }

        return new JsonPlace(start, characters.At(TokenEnd(ref reader)), members, said);
    }

    /// <summary>The text of the key or the value the reader is on, or null when its escapes spell none.</summary>
    private static string? Spelled(ref Utf8JsonReader reader)
    {
        try
        {
            return reader.GetString();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>The byte after the reader's token. The reader leaves the quotes out of what it gives for a text.</summary>
    private static long TokenEnd(ref Utf8JsonReader reader)
    {
        int quotes = reader.TokenType is JsonTokenType.String or JsonTokenType.PropertyName ? 2 : 0;
        return reader.TokenStartIndex + reader.ValueSpan.Length + quotes;
    }

    /// <summary>Where the comma after a value is, past any space and comments, or -1 when something else comes next.</summary>
    private static int CommaAfter(string text, int at)
    {
        while (at < text.Length && (char.IsWhiteSpace(text[at]) || text[at] == '/'))
        {
            at = text[at] == '/' ? JsonSpace.CommentEnd(text, at) : at + 1;
        }

        return at < text.Length && text[at] == ',' ? at : -1;
    }

    /// <summary>
    /// Turns the reader's positions, which count UTF-8 bytes, into positions in the text, which count characters. It's
    /// asked for them from the front to the back, so it goes through the text once.
    /// </summary>
    private sealed class Characters(string text)
    {
        private long _byte;
        private int _character;

        public int At(long target)
        {
            while (_byte < target)
            {
                Rune.DecodeFromUtf16(text.AsSpan(_character), out var rune, out int length);
                _byte += rune.Utf8SequenceLength;
                _character += length;
            }

            return _character;
        }
    }
}
