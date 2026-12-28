using System.Text.RegularExpressions;
using SuperEditor.Records;

namespace SuperEditor.Checking;

/// <summary>One mistake in the project's content, as the game or its build words it, or the editor for one in a scene.</summary>
/// <param name="File">The file it's in, by its path from the project's folder, or null when it's in none.</param>
/// <param name="Line">The line of the file, or null when that isn't known.</param>
public sealed partial record ContentProblem(string? File, int? Line, string Text)
{
    /// <summary>How the line under a mistake begins that says what fixes it.</summary>
    private const string FixStart = "    fix: ";

    /// <summary>
    /// The path of the field it's about, such as <c>healing.amount</c>, or null when it names none. The game begins a
    /// mistake with the field. When it begins another way this can be a word that's no field, which
    /// <see cref="ShowsIn"/> tells.
    /// </summary>
    public string? Field { get; init; }

    /// <summary>The path of the entity it's about, such as <c>door/handle</c>, when the file is a scene's, or null when it's about none.</summary>
    public string? Entity { get; init; }

    /// <summary>The editor command that fixes it, or null when the game knows none.</summary>
    public string? Fix { get; init; }

    /// <summary>Reads what the game prints: a mistake on each line, and under it what fixes it when the game knows.</summary>
    /// <param name="nameOf">What the project calls a file the game names from its content folder.</param>
    public static IReadOnlyList<ContentProblem> FromGame(IEnumerable<string> lines, Func<string, string> nameOf)
    {
        var problems = new List<ContentProblem>();
        foreach (string line in lines)
        {
            if (!line.StartsWith(FixStart, StringComparison.Ordinal))
            {
                problems.Add(FromGame(line, nameOf));
            }
            else if (problems.Count > 0)
            {
                problems[^1] = problems[^1] with { Fix = line[FixStart.Length..] };
            }
        }

        return problems;
    }

    /// <summary>Reads a line the game prints for a mistake: <c>items/axe.json:4: chopPower must be a number</c>. Any other line is in no file.</summary>
    /// <param name="nameOf">What the project calls a file the game names from its content folder.</param>
    public static ContentProblem FromGame(string line, Func<string, string> nameOf) => Read(Game(), line, nameOf);

    /// <summary>Reads an error of the build in a content file, <c>content/items/axe.json(4): error SUPER001: …</c>. Any other is in no file.</summary>
    /// <param name="nameOf">What the project calls a file the build names from the game's folder.</param>
    public static ContentProblem FromBuild(string line, Func<string, string> nameOf) => Read(Build(), line, nameOf);

    /// <summary>Whether a form of a record with this schema has a field to show it beside. The id and what the schema doesn't know have none.</summary>
    public bool ShowsIn(FieldSchema schema)
    {
        FieldSchema? at = Field is null or "id" ? null : schema;
        foreach (Match step in Steps().Matches(Field ?? ""))
        {
            at = step.Value[0] == '[' ? at?.Items : at?.Field(step.Value);
        }

        return at is not null;
    }

    /// <summary>The problem on one line, as compilers print theirs, which editors and agents can go to, and its fix under it.</summary>
    public override string ToString() =>
        (File is null ? Text : Line is null ? $"{File}: {Text}" : $"{File}:{Line}: {Text}") + (Fix is null ? "" : $"\n{FixStart}{Fix}");

    private static ContentProblem Read(Regex form, string line, Func<string, string> nameOf)
    {
        if (form.Match(line) is not { Success: true } match)
        {
            return new ContentProblem(null, null, line);
        }

        string text = match.Groups["text"].Value;
        return new ContentProblem(nameOf(match.Groups["file"].Value), match.Groups["line"] is { Success: true } at ? int.Parse(at.Value) : null, text)
        {
            Field = FieldPath().Match(text) is { Success: true } field ? field.Groups[1].Value : null,
        };
    }

    [GeneratedRegex(@"^(?<file>[^:]+\.(json|scene)|content/[^:]+)(:(?<line>\d{1,9}))?: (?<text>.+)$", RegexOptions.ExplicitCapture)]
    private static partial Regex Game();

    /// <summary>The place at the end is the reader's own, and the line is known already.</summary>
    [GeneratedRegex(@"^(?<file>[^()]+\.(json|scene))\((?<line>\d{1,9})(,\d+)?\): error( \w+)?: (?<text>.+?)( LineNumber: .*)?$", RegexOptions.ExplicitCapture)]
    private static partial Regex Build();

    [GeneratedRegex(@"\[\d+\]|[^.\[\]]+")]
    private static partial Regex Steps();

    /// <summary>What may be a path at the start of a sentence, as in <c>tags[1] must be text</c>. Words of a sentence can look the same.</summary>
    [GeneratedRegex(@"^([a-z_]\w*(?:\.[^\s.\[\]]+|\[\d+\])*) ")]
    private static partial Regex FieldPath();
}
