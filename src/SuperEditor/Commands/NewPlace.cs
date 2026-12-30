using SuperEditor.Browser;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>Checks the path that a file in the content folder is to get.</summary>
internal static class NewPlace
{
    /// <summary>Refuses a new path for a file when that would make it something else, break it or be in the way of another file.</summary>
    public static void Check(CommandCall call, string from, string to)
    {
        if (ContentFiles.IsCookFile(to))
        {
            throw new CommandRefused($"{to} would say how content is cooked, as every file of such a name does. Pick another one.");
        }

        CheckScene(from, to);
        CheckCatalog(call, from, to);
        CheckBeside(call, from, to);
        foreach (string ending in new[] { "", ContentFiles.CookSettings })
        {
            // Settings for a file that was never there would count for the one that comes there.
            if (call.Values.Taken(ContentFolder.InProject(to + ending), but: ContentFolder.InProject(from + ending)) is { } there)
            {
                throw new CommandRefused($"There's a {there} already. Nothing is ever written over it.");
            }
        }
    }

    private static void CheckScene(string from, string to)
    {
        if (ContentFiles.SceneIn(from) is { } scene && ContentFiles.SceneIn(to) is null)
        {
            string folder = SceneNames.IsPrefab(scene) ? ContentFiles.Prefabs : ContentFiles.Scenes;
            throw new CommandRefused($"{from} is the {SceneNames.WordFor(scene)} {scene}, and {SceneNames.WordFor(scene)}s have to be in {folder}. Name a folder there, such as {folder}/props.");
        }

        if (ContentFiles.SceneIn(from) is null && ContentFiles.SceneIn(to) is { } made)
        {
            throw new CommandRefused($"{from} would be a {SceneNames.WordFor(made)} in {ContentFolder.Above(to)}, as every {Path.GetExtension(to)} file there is one. Name another folder.");
        }
    }

    /// <summary>
    /// Refuses to take a record out of its catalog. What names it looks for it there, and another catalog can have records
    /// of another kind.
    /// </summary>
    private static void CheckCatalog(CommandCall call, string from, string to)
    {
        if (!RecordFolder.IsRecord(ContentFiles.NameOf(from)) || ContentFiles.SceneIn(from) is not null || ContentFolder.Above(from) == ContentFolder.Above(to))
        {
            return;
        }

        if (!ContentFiles.HasSchemas(call))
        {
            throw new CommandRefused($"There are no schemas in {RecordFolder.SchemasFolder}, so whether {from} is a record isn't known. Run the game from its source once, which writes them.");
        }

        var was = ContentFiles.CatalogsOf(call, from);
        var now = ContentFiles.CatalogsOf(call, to);
        if (!was.SequenceEqual(now))
        {
            throw new CommandRefused(was.Count == 0
                ? $"{from} would be a record of {now[^1]}, as every JSON file there is one. Name another folder."
                : $"{ContentFiles.RecordIn(call, from)?.Name ?? from} is in the catalog {was[^1]}, and what names it looks for it there. It can only go in a folder of {was[^1]} that's no catalog of its own.");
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
            ".GLTF" => line => ContentFiles.Quoted(line).Select(Uri.UnescapeDataString),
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
            .FirstOrDefault(path => ContentFiles.IsThere(call, path));
        if (beside is not null)
        {
            throw new CommandRefused($"{from} reads {beside} by its path from the folder they're in, so it can't go to another one alone. Move them together by hand.");
        }
    }
}
