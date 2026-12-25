using System.Text.Json;

namespace SuperEditor.Fields;

/// <summary>What a field can hold, from the JSON schema the game writes for its records.</summary>
public interface IFieldSchema
{
    /// <summary>
    /// Whether it's one of these kinds of value, as JSON Schema calls them, such as <c>integer</c>, and never anything
    /// else. One that can also be null still is.
    /// </summary>
    bool IsOnly(params ReadOnlySpan<string> types);

    /// <summary>Whether it can be null.</summary>
    bool AllowsNull { get; }

    /// <summary>What the schema says under a word of JSON Schema's, such as <c>maximum</c>, or null when it doesn't.</summary>
    JsonElement? Says(string word);

    /// <summary>What the schema says for editors alone, under <c>x-super</c>, such as <c>unit</c> or <c>kind</c>, or null when it doesn't.</summary>
    JsonElement? Hint(string word);
}
