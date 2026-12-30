using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>Finds the records that name others, which the schemas say they do, and changes the names in them.</summary>
internal static class RecordReferences
{
    /// <summary>Every place in the project's records that names one of these: the record, its field and the id of the one it names.</summary>
    public static IEnumerable<(RecordFile Record, string Field, string Id)> To(CommandCall call, string catalog, IReadOnlySet<string> ids) =>
        from holder in Holding(call, ids, $"{catalog}/{ids.First()}")
        from found in holder.Texts.InFields(holder.Value)
        where IsOf(found.Schema, catalog) && ids.Contains(found.Text)
        select (holder.Record, found.Field, found.Text);

    /// <summary>Whether a value has this record's name anywhere in it.</summary>
    public static bool Names(JsonElement value, FieldSchema schema, RecordFile record) =>
        new SchemaTexts(schema).In(value).Any(found => found.Text == record.Id && IsOf(found.Schema, record.Catalog));

    /// <summary>Has every record that names this one name it by another id, and gives how many did.</summary>
    public static int Rename(CommandCall call, RecordFile record, string id)
    {
        var changed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (user, _, texts) in Holding(call, [record.Id], record.Name))
        {
            bool any = texts.Change(call.Values, user.File, (field, text, schema) =>
            {
                if (text != record.Id || !IsOf(schema, record.Catalog))
                {
                    return null;
                }

                CheckClear(call, record, user, field, schema);
                return id;
            });
            if (any)
            {
                changed.Add(user.File);
            }
        }

        return changed.Count;
    }

    /// <summary>
    /// The lines of the project's code and scenes that have this id as a text, as <c>file:line</c>. Only a person can
    /// say whether they mean the record.
    /// </summary>
    public static IReadOnlyList<string> Mentions(ProjectFolder project, string id)
    {
        string text = JsonValues.Text(id);
        return FileLines.Named(project, FileLines.Code(project).Concat(Scenes(project)), line => line.Contains(text, StringComparison.Ordinal));
    }

    /// <summary>
    /// Each record that may have one of these texts in it, with what it holds and what its schema says of that.
    /// </summary>
    /// <param name="named">What the texts name, for the refusal when a record that has one can't be read.</param>
    public static IEnumerable<(RecordFile Record, JsonElement Value, SchemaTexts Texts)> Holding(CommandCall call, IReadOnlyCollection<string> texts, string named)
    {
        foreach (string users in call.Records.Catalogs())
        {
            SchemaTexts? schema = null;
            var records = call.Records.Records(users);
            call.Values.ReadTogether(records.Select(listed => listed.Record.File));
            foreach (var (record, readable, _) in records)
            {
                string text = call.Values.Text(record.File) ?? "";
                if (!MayHave(text, texts))
                {
                    continue;
                }

                if (!readable)
                {
                    throw Unreadable(record.File, named);
                }

                schema ??= new SchemaTexts(RecordValue.SchemaOf(call.Records, record));
                yield return (record, JsonFiles.Parse(text), schema);
            }
        }
    }

    /// <summary>
    /// Whether a file may have one of these texts in it. Most have none, and looking for the letters is quicker than
    /// reading them. An escape could hide those.
    /// </summary>
    public static bool MayHave(string text, IEnumerable<string> texts) =>
        text.Contains('\\') || texts.Any(wanted => text.Contains(wanted, StringComparison.Ordinal));

    /// <summary>The refusal for a file that has a name in it and can't be read, so nobody knows what it means there.</summary>
    public static CommandRefused Unreadable(string file, string named) =>
        new($"{file} can't be read, so whether it names {named} isn't known. Fix it by hand first.");

    /// <summary>Whether a text is the id of a record in this catalog.</summary>
    private static bool IsOf(FieldSchema schema, string catalog) => schema.Kind == "ref" && schema.To.Contains(catalog);

    /// <summary>Refuses when the name could mean a record of another catalog, as only a person knows which was meant.</summary>
    private static void CheckClear(CommandCall call, RecordFile record, RecordFile user, string field, FieldSchema schema)
    {
        if (schema.To.FirstOrDefault(to => to != record.Catalog && call.Records.Records(to).Any(listed => listed.Record.Id == record.Id)) is { } other)
        {
            throw new CommandRefused($"{user.Name} names {record.Id} in {field}, which could be {record.Name} or {other}/{record.Id}. Change that by hand first.");
        }
    }

    private static IEnumerable<string> Scenes(ProjectFolder project)
    {
        return In(ContentFiles.Prefabs, SceneNames.PrefabExtension).Concat(In(ContentFiles.Scenes, SceneFolder.Extension));

        IEnumerable<string> In(string name, string extension)
        {
            string folder = Path.Combine(project.Root, RecordFolder.ContentFolder, name);
            return Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*" + extension, SearchOption.AllDirectories).Order(StringComparer.Ordinal) : [];
        }
    }
}
