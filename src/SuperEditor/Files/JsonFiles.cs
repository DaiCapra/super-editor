using System.Text.Json;

namespace SuperEditor.Files;

/// <summary>
/// How a project's JSON files are read, whatever they hold. People write them by hand, so they may have comments and
/// trailing commas in them.
/// </summary>
internal static class JsonFiles
{
    /// <summary>For reading a text piece by piece.</summary>
    public static JsonReaderOptions ReaderOptions { get; } = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>The value a text holds.</summary>
    /// <exception cref="JsonException">The text isn't one JSON value.</exception>
    public static JsonElement Parse(string text) => JsonElement.Parse(text, DocumentOptions);

    /// <summary>What's wrong with a text, without the position the reader's message ends with. The editor's own say the line.</summary>
    public static string Problem(JsonException e)
    {
        int position = e.Message.IndexOf(" LineNumber:", StringComparison.Ordinal);
        return position < 0 ? e.Message : e.Message[..position];
    }
}
