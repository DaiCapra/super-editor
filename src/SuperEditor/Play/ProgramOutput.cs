using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using SuperEditor.Logging;

namespace SuperEditor.Play;

/// <summary>
/// What the build and the game print. Their lines come in on other threads and wait here until <see cref="Drain"/>
/// writes them to the log. On the way it keeps the ones that say why a program failed.
/// </summary>
/// <param name="root">The project's folder, which the files a build names are counted from.</param>
internal sealed partial class ProgramOutput(EditorLog log, string? root)
{
    /// <summary>How many problems are kept from a build or a game that failed.</summary>
    private const int MostProblems = 50;

    /// <summary>How many of a program's last lines are kept, for saying why it failed when it named no error.</summary>
    private const int TailLines = 6;

    private readonly ConcurrentQueue<(LogKind Kind, string Text)> _lines = new();
    private readonly List<string> _errors = [];
    private readonly Queue<string> _tail = new();

    /// <summary>What a program that failed is explained with: the errors it named, or the last it said when it named none.</summary>
    public IReadOnlyList<string> Problems => _errors.Count > 0 ? [.. _errors] : [.. _tail];

    /// <summary>Takes a line from any thread.</summary>
    /// <param name="kind">What the line is in the log.</param>
    public void Add(LogKind kind, string line) => _lines.Enqueue((kind, line));

    /// <summary>Forgets the <see cref="Problems"/> of the program before, for the next one to have its own.</summary>
    public void ClearProblems()
    {
        _errors.Clear();
        _tail.Clear();
    }

    /// <summary>
    /// Takes in what the build or the game has written since the last look, and writes it to the log. A build's lines are
    /// tidied there, as each begins with a file's whole path. A game's keep the spaces they start with, which a stack
    /// trace is read by.
    /// </summary>
    public void Drain()
    {
        while (_lines.TryDequeue(out var printed))
        {
            var (kind, line) = printed;
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            string tidy = Tidy(line);
            bool isError = ErrorLine().IsMatch(line);
            log.Add(kind, kind == LogKind.Build ? tidy : line.TrimEnd(), isError);
            if (isError && _errors.Count < MostProblems && !_errors.Contains(tidy))
            {
                _errors.Add(tidy);
            }

            _tail.Enqueue(line.Trim());
            if (_tail.Count > TailLines)
            {
                _tail.Dequeue();
            }
        }
    }

    /// <summary>An error as a build prints it, without the project it ends with and with its file counted from the root.</summary>
    private string Tidy(string line)
    {
        string text = ProjectSuffix().Replace(line.Trim(), "");
        return root is not null && text.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            ? text[root.Length..].TrimStart('\\', '/')
            : text;
    }

    /// <summary>A compiler's or MSBuild's error: "file(line,column): error CS1002: ..." or "error MSB1009: ...".</summary>
    [GeneratedRegex(@"(^|[:\s])error(\s+[A-Za-z]+\d+)?\s*:")]
    private static partial Regex ErrorLine();

    /// <summary>The project a build names in brackets at the end of each message.</summary>
    [GeneratedRegex(@"\s*\[[^\[\]]+\.\w+proj\]\s*$")]
    private static partial Regex ProjectSuffix();
}
