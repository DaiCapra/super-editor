using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Records;

namespace SuperEditor.Commands;

/// <summary>A place in a record that names another.</summary>
/// <param name="Record">The record that does.</param>
/// <param name="Field">The field it does it in.</param>
/// <param name="Id">The id of the one it names.</param>
internal sealed record RecordUse(RecordFile Record, string Field, string Id);

/// <summary>Finds the records that name others, which the schemas say they do, and changes the names in them.</summary>
internal static class RecordReferences
{
    /// <summary>How many lines that mention an id are listed.</summary>
    private const int MostMentions = 20;

    /// <summary>Folders with nothing in them that a person wrote.</summary>
    private static readonly string[] Built = ["bin", "obj", "node_modules"];

    /// <summary>Every place in the project's records that names one of these.</summary>
    public static IReadOnlyList<RecordUse> To(CommandCall call, string catalog, IReadOnlySet<string> ids)
    {
        var uses = new List<RecordUse>();
        Look(call, catalog, ids, (record, field, value, schema) => Rewritten(value, schema, catalog, id =>
        {
            if (ids.Contains(id))
            {
                uses.Add(new RecordUse(record, field, id));
            }

            return null;
        }));
        return uses;
    }

    /// <summary>Whether a value has this record's name anywhere in it.</summary>
    public static bool Names(JsonElement value, FieldSchema schema, RecordFile record)
    {
        bool found = false;
        Rewritten(value, schema, record.Catalog, id =>
        {
            found |= id == record.Id;
            return null;
        });
        return found;
    }

    /// <summary>Has every record that names this one name it by another id, and gives how many did.</summary>
    public static int Rename(CommandCall call, RecordFile record, string id)
    {
        var changed = new HashSet<string>(StringComparer.Ordinal);
        Look(call, record.Catalog, new HashSet<string> { record.Id }, (user, field, value, schema) =>
        {
            Change([field], value, schema);

            // An object keeps what's round its fields, so each is changed by itself. Anything in a list goes with the list.
            void Change(string[] at, JsonElement value, FieldSchema schema)
            {
                if (value.ValueKind == JsonValueKind.Object)
                {
                    foreach (var member in value.EnumerateObject())
                    {
                        if (schema.Field(member.Name) is { } inside)
                        {
                            Change([.. at, member.Name], member.Value, inside);
                        }
                    }
                }
                else if (Rewritten(value, schema, record.Catalog, name => name == record.Id ? id : null) is { } json)
                {
                    CheckClear(call, record, user, field, schema);
                    call.Values.Set(user.File, at, JsonListText.Change(call.Values.Get(user.File, at)!, json));
                    changed.Add(user.File);
                }
            }
        });
        return changed.Count;
    }

    /// <summary>
    /// The lines of the project's code and scenes that have this id as a text, as <c>file:line</c>. Only a person can
    /// say whether they mean the record.
    /// </summary>
    public static IReadOnlyList<string> Mentions(ProjectFolder project, string id)
    {
        string text = JsonValues.Text(id);
        var lines = new List<string>();
        foreach (string file in Sources(project.Root).Concat(Scenes(project)))
        {
            int number = 0;
            foreach (string line in File.ReadLines(file))
            {
                number++;
                if (line.Contains(text, StringComparison.Ordinal))
                {
                    if (lines.Count == MostMentions)
                    {
                        return [.. lines, "and more"];
                    }

                    lines.Add($"{project.NameOf(file)}:{number}");
                }
            }
        }

        return lines;
    }

    /// <summary>Hands over each field of each record that may name one of these.</summary>
    private static void Look(CommandCall call, string catalog, IReadOnlySet<string> ids, Action<RecordFile, string, JsonElement, FieldSchema> field)
    {
        foreach (string users in call.Records.Catalogs())
        {
            FieldSchema? schema = null;
            foreach (var (record, readable, _, _) in call.Records.Records(users))
            {
                string text = call.Values.Text(record.File) ?? "";

                // Most records name none, and looking for the letters is quicker than reading them. An escape could hide those.
                if (!text.Contains('\\') && !ids.Any(id => text.Contains(id, StringComparison.Ordinal)))
                {
                    continue;
                }

                if (!readable)
                {
                    throw new CommandRefused($"{record.File} can't be read, so whether it names {catalog}/{ids.First()} isn't known. Fix it by hand first.");
                }

                schema ??= RecordValue.SchemaOf(call.Project, record);
                using var json = JsonDocument.Parse(text, JsonFiles.DocumentOptions);
                foreach (var member in json.RootElement.EnumerateObject())
                {
                    if (schema.Field(member.Name) is { } known)
                    {
                        field(record, member.Name, member.Value, known);
                    }
                }
            }
        }
    }

    /// <summary>
    /// A value with the ids of this catalog's records in it changed, or null when none was. <paramref name="change"/>
    /// gives the new one, or null to leave it.
    /// </summary>
    private static string? Rewritten(JsonElement value, FieldSchema schema, string catalog, Func<string, string?> change)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String when schema.Kind == "ref" && schema.To.Contains(catalog):
                return JsonValues.TextOf(value.GetRawText()) is { } id && change(id) is { } other ? JsonValues.Text(other) : null;
            case JsonValueKind.Array when schema.Items is { } items:
                var all = value.EnumerateArray().Select(item => (item, now: Rewritten(item, items, catalog, change))).ToList();
                return all.Exists(item => item.now is not null) ? JsonValues.List(all.Select(item => item.now ?? JsonValues.Spaced(item.item))) : null;
            case JsonValueKind.Object:
                var members = value.EnumerateObject()
                    .Select(member => (member, now: schema.Field(member.Name) is { } field ? Rewritten(member.Value, field, catalog, change) : null))
                    .ToList();
                return members.Exists(member => member.now is not null)
                    ? JsonValues.Object(members.Select(member => (member.member.Name, member.now ?? JsonValues.Spaced(member.member.Value))))
                    : null;
            default:
                return null;
        }
    }

    /// <summary>Refuses when the name could mean a record of another catalog, as only a person knows which was meant.</summary>
    private static void CheckClear(CommandCall call, RecordFile record, RecordFile user, string field, FieldSchema schema)
    {
        while (schema.Items is { } items)
        {
            schema = items;
        }

        foreach (string other in schema.To.Where(other => other != record.Catalog))
        {
            if (call.Records.Records(other).Any(listed => listed.Record.Id == record.Id))
            {
                throw new CommandRefused($"{user.Name} names {record.Id} in {field}, which could be {record.Name} or {other}/{record.Id}. Change that by hand first.");
            }
        }
    }

    private static IEnumerable<string> Scenes(ProjectFolder project)
    {
        string scenes = Path.Combine(project.Root, "content", "scenes");
        return Directory.Exists(scenes) ? Directory.EnumerateFiles(scenes, "*.json", SearchOption.AllDirectories).Order(StringComparer.Ordinal) : [];
    }

    private static IEnumerable<string> Sources(string folder)
    {
        foreach (string file in Directory.EnumerateFiles(folder, "*.cs").Order(StringComparer.Ordinal))
        {
            yield return file;
        }

        foreach (string inside in Directory.EnumerateDirectories(folder).Order(StringComparer.Ordinal))
        {
            string name = Path.GetFileName(inside);
            if (!name.StartsWith('.') && !Built.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                foreach (string file in Sources(inside))
                {
                    yield return file;
                }
            }
        }
    }
}
