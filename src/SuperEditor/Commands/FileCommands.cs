using SuperEditor.Browser;
using SuperEditor.Records;

namespace SuperEditor.Commands;

/// <summary>What the commands on any file of the content folder do. <see cref="CommandList"/> says how each is written.</summary>
internal static class FileCommands
{
    /// <summary>How many of what was changed are named one by one.</summary>
    private const int Few = 5;

    /// <summary>
    /// Gives a file another name in its folder, or a content record another id. <see cref="ContentFiles.Named"/> says which
    /// of the two is meant.
    /// </summary>
    public static CommandResult Rename(CommandCall call)
    {
        string named = call.Arguments.Next();
        if (ContentFiles.Named(call, named) is not { } path)
        {
            return RecordCommands.Rename(call, call.Records.Find(named));
        }

        string name = call.Arguments.Next();
        call.Arguments.End();
        string to = ContentFiles.Renamed(path, name);
        if (to == path)
        {
            return new CommandResult(true, $"{path} is already called that.");
        }

        CheckId(call, path, to);
        return Move(call, path, to);
    }

    /// <summary>Puts a file in another folder, or a content record's file in another folder of its catalog.</summary>
    public static CommandResult Move(CommandCall call)
    {
        string named = call.Arguments.Next();
        string path = ContentFiles.Named(call, named) ?? call.Records.Find(named).File[(RecordFolder.ContentFolder.Length + 1)..];
        string folder = ContentFiles.NextFolder(call, path);
        call.Arguments.End();
        if (folder == ContentFolder.Above(path))
        {
            throw new CommandRefused($"{path} is in {ContentFolder.InProject(folder)} already.");
        }

        return Move(call, path, folder.Length == 0 ? ContentFiles.NameOf(path) : $"{folder}/{ContentFiles.NameOf(path)}");
    }

    /// <summary>Gives a file another path and has everything that names it follow, and answers with what that changed.</summary>
    private static CommandResult Move(CommandCall call, string from, string to)
    {
        ContentFiles.CheckPlace(call, from, to);
        string? record = ContentFiles.RecordIn(call, from)?.Name;
        var references = new FileReferences(call, from, to);
        references.Change();
        string lines = Lines("These lines have the old name too and weren't changed:", references.Mentions())
            + Lines("These rules for the cook fit only the old name or only the new one, and weren't changed:", references.Rules())
            + Lines("These lines name files by their paths from the folder it was in, and weren't changed:", references.Beside());

        call.Values.Move(ContentFolder.InProject(from), ContentFolder.InProject(to));
        if (references.HasSettings)
        {
            call.Values.Move(ContentFolder.InProject(from + ContentFiles.CookSettings), ContentFolder.InProject(to + ContentFiles.CookSettings));
        }

        string what = ContentFiles.SceneIn(from) is { } scene ? $"The scene {scene} is now {ContentFiles.SceneIn(to)}, in {ContentFolder.InProject(to)}"
            : record is not null ? $"{record} is now in {ContentFolder.InProject(to)}"
            : $"{from} is now {to}";
        string[] also = [.. new[] { Counted(references.Records, "record"), Counted(references.SceneNames, "scene"), Counted(references.Files, "other file") }.OfType<string>()];
        return new CommandResult(true, $"{what}{(also.Length == 0 ? "" : $", also in {Wording.Listed(also)}")}.{(references.HasSettings ? " Its cook settings went along." : "")}{lines}");
    }

    /// <summary>
    /// Refuses to rename only the file of a record that's called what the record's id is, as the two would no longer be the
    /// same. One that has another name can get the record's.
    /// </summary>
    private static void CheckId(CommandCall call, string path, string to)
    {
        if (ContentFiles.RecordIn(call, path) is { } record && Path.GetFileNameWithoutExtension(path) == record.Id)
        {
            string rename = $"rename {CommandArguments.Written(record.Name)} {CommandArguments.Written(Path.GetFileNameWithoutExtension(to))}";
            throw new CommandRefused($"{path} is called what the record in it is, {record.Name}. Use {rename}, which changes both and what names it.");
        }
    }

    /// <summary>How many were changed, with their names when they're few, such as <c>2 scenes (crypt and props/torch)</c>. Null for none.</summary>
    private static string? Counted(IReadOnlyCollection<string> names, string what) => names.Count == 0 ? null
        : $"{names.Count} {what}{(names.Count == 1 ? "" : "s")}{(names.Count > Few ? "" : $" ({Wording.Sorted(names)})")}";

    private static string Lines(string heading, IReadOnlyList<string> lines) => lines.Count == 0 ? "" : $"\n{heading}\n{string.Join('\n', lines)}";
}
