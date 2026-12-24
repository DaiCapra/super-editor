using System.Text.Json;
using System.Text.Json.Nodes;

namespace SuperEditor.Tests.Files;

/// <summary>Texts with comments and trailing commas in them read whole, to compare what a change made of one with.</summary>
internal static class LenientJson
{
    private static readonly JsonDocumentOptions Options = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    public static JsonNode? Parse(string text) => JsonNode.Parse(text, documentOptions: Options);

    /// <summary>Sets a value and makes the objects that are missing on the way to it.</summary>
    public static void Set(JsonNode document, string[] path, JsonNode? value)
    {
        foreach (string key in path[..^1])
        {
            document = document[key] ??= new JsonObject();
        }

        document[path[^1]] = value;
    }
}
