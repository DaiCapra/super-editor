using System.Text.RegularExpressions;
using SuperEditor.Browser;
using SuperEditor.Files;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>
/// Reads the names of files in the content folder that a command is given, and refuses the ones that can't be right. A
/// file is named by its path from there, such as <c>models/axe.glb</c>, which is what the engine calls it too.
/// </summary>
internal static partial class ContentFiles
{
    /// <summary>What's written for the content folder itself.</summary>
    public const string Top = "/";

    /// <summary>The file with the rules for how everything in its folder is cooked.</summary>
    public const string CookRules = "cook.json";

    /// <summary>What comes after a file's name for the file with its own settings for that, such as <c>axe.glb.cook.json</c>.</summary>
    public const string CookSettings = "." + CookRules;

    private const string Scenes = "scenes";

    /// <summary>The endings of two parts that say what a file is, which the engine tells from the last part alone.</summary>
    private static readonly string[] LongEndings = [".material.cs", ".material.json", ".ambience.json", ".lut.png"];

    /// <summary>The last part of a path.</summary>
    public static string NameOf(string path) => path[(path.LastIndexOf('/') + 1)..];

    /// <summary>The name of the scene in a file, or null when it's no scene's.</summary>
    public static string? SceneIn(string path) =>
        ContentFolder.IsIn(path, Scenes) && RecordFolder.IsRecord(NameOf(path)) ? path[(Scenes.Length + 1)..^SceneFolder.Extension.Length] : null;

    /// <summary>
    /// The path of the file a name is of, or null when it's a record's name to look up. A name is a record's when there's
    /// one called that, and otherwise a file's when it has an extension or there's such a file. One that isn't there is
    /// refused.
    /// </summary>
    public static string? Named(CommandCall call, string name)
    {
        if (call.Records.Catalogs().Where(catalog => ContentFolder.IsIn(name, catalog)).SelectMany(call.Records.Records).Any(listed => listed.Readable && listed.Record.Name == name))
        {
            return null;
        }

        string path = InContent(name);
        string? there = path.Split('/').All(NewRecord.CanBeFile) ? call.Project.Called(ContentFolder.InProject(path)) : null;
        bool exact = there == ContentFolder.InProject(path);
        if (exact && Directory.Exists(call.Project.FileOf(there!)))
        {
            throw new CommandRefused($"{path} is a folder, and only one file goes at a time. Name a file in it.");
        }

        if (!exact && !NameOf(path).Contains('.'))
        {
            return null;
        }

        if (!exact)
        {
            throw new CommandRefused(there is null
                ? $"There's no {CommandArguments.Written(path)} in the content folder. A file is named by its path from there, such as models/axe.glb."
                : $"There's no {path} in the content folder. It has {there[(RecordFolder.ContentFolder.Length + 1)..]}, and the case of a name counts.");
        }

        CheckCookFile(call, path);
        return path;
    }

    /// <summary>What a file is called in its folder by a new name. One with no extension gets the file's own.</summary>
    public static string Renamed(string path, string name)
    {
        string ending = EndingOf(path);
        if (name.Contains('/'))
        {
            throw new CommandRefused($"{CommandArguments.Written(name)} can't be a name, as a slash goes between folders. move puts a file in another one.");
        }

        if (!NewRecord.CanBeFile(name))
        {
            throw new CommandRefused($"{CommandArguments.Written(name)} can't be a file's name on every system. Use letters, numbers and dashes, such as steel-axe{ending}.");
        }

        if (Path.GetExtension(name).Length == 0)
        {
            return RelativePaths.Beside(path, name + ending);
        }

        return EndingOf(name).Equals(ending, StringComparison.OrdinalIgnoreCase)
            ? RelativePaths.Beside(path, name)
            : throw new CommandRefused($"{name} would be another kind of file than {NameOf(path)}. Give it one {(ending.Length == 0 ? "with no dot in it" : $"that ends in {ending}")}.");
    }

    /// <summary>Takes the argument that names a folder a file goes in, which needn't be there yet.</summary>
    /// <param name="path">The file.</param>
    public static string NextFolder(CommandCall call, string path)
    {
        string written = call.Arguments.Next();
        string folder = written is Top or RecordFolder.ContentFolder ? "" : InContent(written.Length > 1 && written.EndsWith('/') ? written[..^1] : written);
        if (folder.Length == 0)
        {
            return folder;
        }

        string[] parts = folder.Split('/');
        if (!parts.All(NewRecord.CanBeFile))
        {
            throw new CommandRefused($"{CommandArguments.Written(written)} can't be a folder in the content folder. Name one by its path from there, such as models/tools, or {Top} for the content folder itself.");
        }

        if (EndingOf(path) is { Length: > 0 } ending && folder.EndsWith(ending, StringComparison.OrdinalIgnoreCase))
        {
            throw new CommandRefused($"{folder} reads like a file. Name the folder alone that {NameOf(path)} goes in. rename gives it another name.");
        }

        // A folder that's there in another case is the same one on Windows, and another one on other systems.
        for (int count = 1; count <= parts.Length; count++)
        {
            string wanted = ContentFolder.InProject(string.Join('/', parts.Take(count)));
            if (call.Project.Called(wanted) is not { } there)
            {
                break;
            }

            if (there != wanted)
            {
                throw new CommandRefused($"There's no folder {wanted}, but there's {there}, and the case of a name counts. Write it as it is.");
            }

            if (!Directory.Exists(call.Project.FileOf(there)))
            {
                throw new CommandRefused($"{there} is a file, so nothing can go in it.");
            }
        }

        return folder;
    }

    /// <summary>Refuses a new path for a file when that would make it something else, break it or be in the way of another file.</summary>
    public static void CheckPlace(CommandCall call, string from, string to)
    {
        if (IsCookFile(to))
        {
            throw new CommandRefused($"{to} would say how content is cooked, as every file of such a name does. Pick another one.");
        }

        CheckScene(from, to);
        CheckCatalog(call, from, to);
        CheckBeside(call, from, to);
        foreach (string ending in new[] { "", CookSettings })
        {
            // Settings for a file that was never there would count for the one that comes there.
            if (call.Values.Taken(ContentFolder.InProject(to + ending), but: ContentFolder.InProject(from + ending)) is { } there)
            {
                throw new CommandRefused($"There's a {there} already. Nothing is ever written over it.");
            }
        }
    }

    /// <summary>The record in a file, as the innermost catalog it's in has it, or null when it's no record that can be read.</summary>
    public static RecordFile? RecordIn(CommandCall call, string path) => CatalogsOf(call, path)
        .AsEnumerable()
        .Reverse()
        .SelectMany(call.Records.Records)
        .FirstOrDefault(listed => listed.Readable && listed.Record.File == ContentFolder.InProject(path))?.Record;

    /// <summary>The texts in quotes on a line of code or JSON.</summary>
    public static IEnumerable<string> Quoted(string line) => InQuotes().Matches(line).Select(match => match.Groups[1].Value);

    /// <summary>Whether a file that a path leads to is there, however the path came about.</summary>
    public static bool IsThere(CommandCall call, string? path) =>
        path is { Length: > 0 } && NameOf(path).Contains('.') && !path.StartsWith("../", StringComparison.Ordinal) && call.Values.Exists(ContentFolder.InProject(path));

    [GeneratedRegex("""
        "([^"]*)"
        """)]
    private static partial Regex InQuotes();

    /// <summary>A path as it's written from the content folder, when it may be written from the project's.</summary>
    private static string InContent(string name) =>
        name.StartsWith(RecordFolder.ContentFolder + "/", StringComparison.Ordinal) ? name[(RecordFolder.ContentFolder.Length + 1)..] : name;

    /// <summary>The end of a file's name that says what kind of file it is.</summary>
    private static string EndingOf(string path) =>
        LongEndings.FirstOrDefault(ending => path.EndsWith(ending, StringComparison.OrdinalIgnoreCase)) ?? Path.GetExtension(path);

    /// <summary>Whether a file has settings for the cook and isn't content itself.</summary>
    private static bool IsCookFile(string path) => NameOf(path) == CookRules || path.EndsWith(CookSettings, StringComparison.Ordinal);

    private static void CheckCookFile(CommandCall call, string path)
    {
        if (!IsCookFile(path))
        {
            return;
        }

        throw new CommandRefused(NameOf(path) != CookRules && path[..^CookSettings.Length] is var of && IsThere(call, of)
            ? $"{path} says how {of} is cooked, and goes along with it. Name that file."
            : $"{path} says how content is cooked, and what it's for hangs on where it is and what it's called. Move it by hand.");
    }

    private static void CheckScene(string from, string to)
    {
        if (SceneIn(from) is { } scene && SceneIn(to) is null)
        {
            throw new CommandRefused($"{from} is the scene {scene}, and scenes have to be in {Scenes}. Name a folder there, such as {Scenes}/props.");
        }

        if (SceneIn(from) is null && SceneIn(to) is not null)
        {
            throw new CommandRefused($"{from} would be a scene in {ContentFolder.Above(to)}, as every JSON file there is one. Name another folder.");
        }
    }

    /// <summary>
    /// Refuses to take a record out of its catalog. What names it looks for it there, and another catalog can have records
    /// of another kind.
    /// </summary>
    private static void CheckCatalog(CommandCall call, string from, string to)
    {
        if (!RecordFolder.IsRecord(NameOf(from)) || SceneIn(from) is not null || ContentFolder.Above(from) == ContentFolder.Above(to))
        {
            return;
        }

        if (!HasSchemas(call))
        {
            throw new CommandRefused($"There are no schemas in {RecordFolder.SchemasFolder}, so whether {from} is a record isn't known. Run the game from its source once, which writes them.");
        }

        var was = CatalogsOf(call, from);
        var now = CatalogsOf(call, to);
        if (!was.SequenceEqual(now))
        {
            throw new CommandRefused(was.Count == 0
                ? $"{from} would be a record of {now[^1]}, as every JSON file there is one. Name another folder."
                : $"{RecordIn(call, from)?.Name ?? from} is in the catalog {was[^1]}, and what names it looks for it there. It can only go in a folder of {was[^1]} that's no catalog of its own.");
        }
    }

    /// <summary>
    /// Refuses to take a model to another folder when it's in several files, as it finds the others by their paths from its
    /// own folder.
    /// </summary>
    private static void CheckBeside(CommandCall call, string from, string to)
    {
        string folder = ContentFolder.Above(from);
        Func<string, IEnumerable<string>>? named = Path.GetExtension(from).ToUpperInvariant() switch
        {
            ".GLTF" => line => Quoted(line).Select(Uri.UnescapeDataString),
            ".OBJ" => line => line.StartsWith("mtllib ", StringComparison.Ordinal) ? [line["mtllib ".Length..].Trim()] : [],
            _ => null,
        };
        if (named is null || folder == ContentFolder.Above(to))
        {
            return;
        }

        string? beside = File.ReadLines(call.Project.FileOf(ContentFolder.InProject(from)))
            .SelectMany(named)
            .Select(text => RelativePaths.To(folder, text))
            .FirstOrDefault(path => IsThere(call, path));
        if (beside is not null)
        {
            throw new CommandRefused($"{from} reads {beside} by its path from the folder they're in, so it can't go to another one alone. Move them together by hand.");
        }
    }

    /// <summary>Whether the game has written what its records are.</summary>
    public static bool HasSchemas(CommandCall call) => Directory.Exists(call.Project.FileOf(RecordFolder.SchemasFolder));

    /// <summary>The catalogs a path is in, as one can be in another, with the innermost last.</summary>
    private static List<string> CatalogsOf(CommandCall call, string path) => [.. call.Records.Catalogs().Where(catalog => ContentFolder.IsIn(path, catalog))];
}
