using SuperEditor.Browser;

namespace SuperEditor.Commands;

/// <summary>
/// The paths that a file in the content folder has in it and that count from the folder it's in, such as
/// <c>../materials/bricks.material.cs</c>. Every other path here counts from the content folder.
/// </summary>
internal static class RelativePaths
{
    private const string Up = "..";

    /// <summary>What the engine reads such paths from: a file's cook settings, an ambience and a variant of a material.</summary>
    private static readonly string[] Holders = [ContentFiles.CookSettings, ".ambience.json", ".material.json"];

    /// <summary>Whether the engine takes the texts in a file for such paths, where they're one.</summary>
    public static bool AreIn(string path) =>
        ContentFiles.NameOf(path) != ContentFiles.CookRules && Holders.Any(ending => path.EndsWith(ending, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The path that a text leads to from a folder, or null when it's no path that counts from there. One that leads out of
    /// the content folder starts with the steps up from it.
    /// </summary>
    public static string? To(string folder, string text)
    {
        if (text.Length == 0 || text[0] is '/' or '\\' || text.Contains(':'))
        {
            return null;
        }

        List<string> path = [.. Parts(folder)];
        foreach (string part in text.Replace('\\', '/').Split('/').Where(part => part.Length > 0 && part != "."))
        {
            if (part == Up && path.Count > 0 && path[^1] != Up)
            {
                path.RemoveAt(path.Count - 1);
            }
            else
            {
                path.Add(part);
            }
        }

        return string.Join('/', path);
    }

    /// <summary>What a file in a folder writes for a path.</summary>
    public static string From(string folder, string path)
    {
        string[] at = Parts(folder);
        string[] to = Parts(path);
        int same = at.Zip(to.SkipLast(1)).TakeWhile(parts => parts.First == parts.Second).Count();
        return string.Join('/', Enumerable.Repeat(Up, at.Length - same).Concat(to.Skip(same)));
    }

    /// <summary>The path of what a file beside another is called there.</summary>
    public static string Beside(string path, string name) => ContentFolder.Above(path) is { Length: > 0 } folder ? $"{folder}/{name}" : name;

    private static string[] Parts(string path) => path.Length == 0 ? [] : path.Split('/');
}
