namespace SuperEditor.Commands;

/// <summary>Finds the lines that still say an old name, which a command lists for a person to look at.</summary>
internal static class FileLines
{
    /// <summary>How many lines are listed at most.</summary>
    private const int Most = 20;

    /// <summary>Folders with nothing in them that a person wrote.</summary>
    private static readonly string[] Built = ["bin", "obj", "node_modules"];

    /// <summary>The lines of the project's files that fit, as <c>file:line</c>, and only the first of very many.</summary>
    /// <param name="files">The files by their full paths.</param>
    public static IReadOnlyList<string> Named(ProjectFolder project, IEnumerable<string> files, Func<string, bool> fits) =>
        Few(files.SelectMany(file => In(project.NameOf(file), File.ReadLines(file), fits)));

    /// <summary>The lines of one file that fit, as <c>file:line</c>.</summary>
    public static IEnumerable<string> In(string name, IEnumerable<string> lines, Func<string, bool> fits) =>
        lines.Index().Where(line => fits(line.Item)).Select(line => $"{name}:{line.Index + 1}");

    /// <summary>The first of many lines, which says that there are more.</summary>
    public static IReadOnlyList<string> Few(IEnumerable<string> lines)
    {
        string[] first = [.. lines.Take(Most + 1)];
        return first.Length > Most ? [.. first[..Most], "and more"] : first;
    }

    /// <summary>The project's code files by their full paths, without what was built.</summary>
    public static IEnumerable<string> Code(ProjectFolder project) => CodeIn(project.Root);

    private static IEnumerable<string> CodeIn(string folder) =>
        Directory.EnumerateFiles(folder, "*.cs").Order(StringComparer.Ordinal)
            .Concat(Directory.EnumerateDirectories(folder).Where(IsWritten).Order(StringComparer.Ordinal).SelectMany(CodeIn));

    private static bool IsWritten(string folder) =>
        Path.GetFileName(folder) is var name && !name.StartsWith('.') && !Built.Contains(name, StringComparer.OrdinalIgnoreCase);
}
