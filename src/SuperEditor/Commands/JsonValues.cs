using System.Text.Encodings.Web;
using System.Text.Json;
using SuperEditor.Files;

namespace SuperEditor.Commands;

/// <summary>
/// Looks at values that are kept as their JSON text. Text from a file may have comments and trailing commas in it, as
/// the project's files do. Nothing here writes: <see cref="JsonText"/> is what changes a file's text.
/// </summary>
public static class JsonValues
{
    /// <summary>A comment or a second key of the same name in a new value would only break or confuse the file it goes into.</summary>
    private static readonly JsonDocumentOptions Strict = new() { AllowDuplicateProperties = false };

    /// <summary>Leaves letters of every language as they are, so what's written stays readable.</summary>
    private static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>A text as JSON, in its quotes.</summary>
    public static string Text(string text) => JsonSerializer.Serialize(text, Readable);

    /// <summary>A value on one line, without the comments and line breaks a file may have in it.</summary>
    public static string OneLine(JsonElement value) => JsonSerializer.Serialize(value, Readable);

    /// <summary>A value on one line with a space after each comma and inside each brace, as people write one by hand.</summary>
    public static string Spaced(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Array => List(value.EnumerateArray().Select(Spaced)),
        JsonValueKind.Object => Object(value.EnumerateObject().Select(member => (member.Name, Spaced(member.Value)))),
        JsonValueKind.String => Text(value.GetString()!),
        _ => value.GetRawText(),
    };

    /// <summary>A list of values that are JSON already, such as <c>[0, 0.5, -2]</c>.</summary>
    public static string List(IEnumerable<string> items) => $"[{string.Join(", ", items)}]";

    /// <summary>An object of values that are JSON already, such as <c>{ "amount": 15 }</c>.</summary>
    public static string Object(IEnumerable<(string Name, string Json)> members)
    {
        string inside = string.Join(", ", members.Select(member => $"{Text(member.Name)}: {member.Json}"));
        return inside.Length == 0 ? "{}" : $"{{ {inside} }}";
    }

    /// <summary>Whether a text is one JSON value and nothing else.</summary>
    public static bool IsValue(string text)
    {
        try
        {
            using var value = JsonDocument.Parse(text, Strict);
            ReadTexts(value.RootElement);
            return true;
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    /// <summary>Whether two values are the same, however each is written, such as <c>[1,0]</c> and <c>[1.0, 0]</c>. Null is no value.</summary>
    public static bool Same(string? one, string? other)
    {
        if (one is null || other is null || one == other)
        {
            return one == other;
        }

        using var first = JsonDocument.Parse(one, JsonFiles.DocumentOptions);
        using var second = JsonDocument.Parse(other, JsonFiles.DocumentOptions);
        try
        {
            return JsonElement.DeepEquals(first.RootElement, second.RootElement);
        }
        catch (InvalidOperationException)
        {
            // One has escapes in it that spell no text, such as "\ud800", so it's only the same as itself.
            return false;
        }
    }

    public static bool IsObject(string? value)
    {
        if (value is null)
        {
            return false;
        }

        using var read = JsonDocument.Parse(value, JsonFiles.DocumentOptions);
        return read.RootElement.ValueKind == JsonValueKind.Object;
    }

    /// <summary>An object's keys in the order it has them, or none for anything else.</summary>
    public static IReadOnlyList<string> Keys(string? value)
    {
        if (value is null)
        {
            return [];
        }

        using var read = JsonDocument.Parse(value, JsonFiles.DocumentOptions);
        return read.RootElement.ValueKind == JsonValueKind.Object ? [.. read.RootElement.EnumerateObject().Select(key => key.Name)] : [];
    }

    /// <summary>The text a value is, or null when it's something else or has escapes in it that spell no text.</summary>
    public static string? TextOf(string? value)
    {
        if (value is null)
        {
            return null;
        }

        using var read = JsonDocument.Parse(value, JsonFiles.DocumentOptions);
        try
        {
            return read.RootElement.ValueKind == JsonValueKind.String ? read.RootElement.GetString() : null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Reads every text in a value and every key, which is what finds an escape that spells none. Reading the JSON doesn't.
    /// </summary>
    /// <exception cref="InvalidOperationException">There's such an escape in it.</exception>
    internal static void ReadTexts(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.String)
        {
            value.GetString();
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
            {
                ReadTexts(item);
            }
        }
        else if (value.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in value.EnumerateObject())
            {
                _ = property.Name;
                ReadTexts(property.Value);
            }
        }
    }
}
