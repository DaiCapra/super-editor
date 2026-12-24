using System.Text;
using System.Text.Json;

namespace SuperEditor.Files;

/// <summary>
/// One value in a JSON text: the character it starts at, the one after its last, and what's in it when it's an object,
/// in the order the text has it. Every other value has no <see cref="Members"/>.
/// </summary>
internal sealed record JsonPlace(int Start, int End, List<JsonMember> Members)
{
    /// <summary>
    /// Which member has this key, or -1 when none has. When a key is written twice it's the last one, as it is for
    /// everything that reads these files with <c>System.Text.Json</c>.
    /// </summary>
    public int IndexOf(string key) => Members.FindLastIndex(member => member.Key == key);
}

/// <summary>
/// One key of an object with its value, from the key's opening quote on. <paramref name="Comma"/> is where the comma
/// after it stands, or -1 when it has none.
/// </summary>
internal sealed record JsonMember(string Key, int Start, int KeyEnd, JsonPlace Value, int Comma)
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

    /// <summary>
    /// Every text in a value, at any depth, with where it stands, quotes included. Keys aren't among them, and nor is one
    /// whose escapes spell no text.
    /// </summary>
    public static IReadOnlyList<(int Start, int End, string Value)> Texts(string text)
    {
        var texts = new List<(int, int, string)>();
        var characters = new Characters(text);
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(text), JsonFiles.ReaderOptions);
        try
        {
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.String && Spelled(ref reader) is { } value)
                {
                    texts.Add((characters.At(reader.TokenStartIndex), characters.At(TokenEnd(ref reader)), value));
                }
            }
        }
        catch (JsonException e)
        {
            throw new JsonTextException($"Line {(e.LineNumber ?? 0) + 1} isn't valid JSON: {JsonFiles.Problem(e)}");
        }

        return texts;
    }

    /// <summary>Where each item of a text that is a list stands, or none for any other text.</summary>
    public static IReadOnlyList<(int Start, int End)> Items(string text)
    {
        var items = new List<(int, int)>();
        var characters = new Characters(text);
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(text), JsonFiles.ReaderOptions);
        try
        {
            if (reader.Read() && reader.TokenType == JsonTokenType.StartArray)
            {
                while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
                {
                    int start = characters.At(reader.TokenStartIndex);
                    reader.Skip();
                    items.Add((start, characters.At(TokenEnd(ref reader))));
                }
            }
        }
        catch (JsonException e)
        {
            throw new JsonTextException($"Line {(e.LineNumber ?? 0) + 1} isn't valid JSON: {JsonFiles.Problem(e)}");
        }

        return items;
    }

    /// <summary>Reads one value, with the reader on its first token.</summary>
    private static JsonPlace ReadValue(ref Utf8JsonReader reader, string text, Characters characters)
    {
        int start = characters.At(reader.TokenStartIndex);
        List<JsonMember> members = [];
        if (reader.TokenType == JsonTokenType.StartArray)
        {
            reader.Skip();
        }
        else if (reader.TokenType == JsonTokenType.StartObject)
        {
            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                string key = Key(ref reader);
                int keyStart = characters.At(reader.TokenStartIndex);
                int keyEnd = characters.At(TokenEnd(ref reader));
                reader.Read();
                var value = ReadValue(ref reader, text, characters);
                members.Add(new JsonMember(key, keyStart, keyEnd, value, CommaAfter(text, value.End)));
            }
        }

        return new JsonPlace(start, characters.At(TokenEnd(ref reader)), members);
    }

    /// <summary>The key the reader is on. One whose escapes spell no text is known by how it's written.</summary>
    private static string Key(ref Utf8JsonReader reader) => Spelled(ref reader) ?? Encoding.UTF8.GetString(reader.ValueSpan);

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
