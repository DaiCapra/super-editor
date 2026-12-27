using System.Text.Json;
using System.Text.RegularExpressions;
using SuperEditor.Browser;
using SuperEditor.Files;

namespace SuperEditor.Commands;

/// <summary>Reads the rules for how content is cooked, which say by a pattern which files each is for.</summary>
internal static partial class CookPatterns
{
    /// <summary>
    /// The patterns of a file of rules that fit only one of the two paths, and the paths in it that lead to the file, each
    /// as the file writes it. They all count from its folder.
    /// </summary>
    /// <param name="path">The file of rules.</param>
    /// <param name="text">What's in that file.</param>
    /// <param name="from">The path that a file has.</param>
    /// <param name="to">The path it gets.</param>
    public static IEnumerable<string> Telling(string path, string text, string from, string to)
    {
        string folder = ContentFolder.Above(path);
        JsonElement value;
        try
        {
            value = JsonFiles.Parse(text);
            JsonValues.ReadTexts(value);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // The cook says what's wrong with it. A line with the file's own name is still worth a look.
            return [ContentFiles.NameOf(from)];
        }

        IEnumerable<JsonElement> rules = value.ValueKind == JsonValueKind.Object && value.TryGetProperty("rules", out var list) && list.ValueKind == JsonValueKind.Array ? list.EnumerateArray() : [];
        var patterns = rules
            .Where(rule => rule.ValueKind == JsonValueKind.Object)
            .Select(rule => rule.TryGetProperty("match", out var match) ? JsonValues.TextOf(match) : null)
            .OfType<string>()
            .Where(pattern => Fits(pattern, from) != Fits(pattern, to));
        return patterns.Concat(SceneTexts.Texts(value).Where(text => RelativePaths.To(folder, text) == from)).Select(JsonValues.Text);

        bool Fits(string pattern, string file) => ContentFolder.IsIn(file, folder)
            && Regex.IsMatch(folder.Length == 0 ? file : file[(folder.Length + 1)..], Pattern(pattern), RegexOptions.Singleline | RegexOptions.CultureInvariant);
    }

    /// <summary>
    /// A rule's pattern as the engine reads it: a star stays inside one part of a path, and two as a whole part cross any
    /// number of them.
    /// </summary>
    private static string Pattern(string pattern) => $"^{Wildcards().Replace(pattern, part => part.Value switch
    {
        "**/" when part.Index == 0 || pattern[part.Index - 1] == '/' => "(?:[^/]+/)*",
        "**" when (part.Index == 0 || pattern[part.Index - 1] == '/') && part.Index + 2 == pattern.Length => ".*",
        "?" => "[^/]",
        ['*', ..] => part.Value.EndsWith('/') ? "[^/]*/" : "[^/]*",
        var plain => Regex.Escape(plain),
    })}$";

    [GeneratedRegex(@"\*\*/|\*+|\?|[^*?]+")]
    private static partial Regex Wildcards();
}
