using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>
/// Goes through the texts in a file at any depth, each with what the file's schema says of it, such as that it's the id
/// of a record or the name of a model. A text the schema has nothing for isn't among them.
/// </summary>
/// <param name="root">The schema of the whole file.</param>
internal sealed class SchemaTexts(FieldSchema root)
{
    /// <summary>The texts in a file's value.</summary>
    public IEnumerable<(string Text, FieldSchema Schema)> In(JsonElement value) => In(value, root);

    /// <summary>The fields of a file's value that its schema knows, each with the texts in it.</summary>
    public IEnumerable<(string Field, string Text, FieldSchema Schema)> InFields(JsonElement value) =>
        from field in Fields(value, root)
        from found in In(field.Value, field.Schema)
        select (field.Name, found.Text, found.Schema);

    /// <summary>
    /// Changes the texts in a file, and says whether any did. <paramref name="change"/> is handed the name of the field at
    /// the top that a text is in, the text and its schema, and gives the new text, or null to leave it.
    /// </summary>
    public bool Change(RecordedValues values, string file, Func<string, string, FieldSchema, string?> change)
    {
        try
        {
            var changed = new List<(IReadOnlyList<string> Path, string Json)>();
            Look([], JsonFiles.Parse(values.Text(file)!), root);
            if (changed.Count == 0)
            {
                return false;
            }

            // In a list over several lines, what stays keeps its lines and comments.
            var before = values.GetEach(file, changed.Select(value => value.Path));
            values.SetEach(file, [.. changed.Zip(before, (value, was) => (value.Path, JsonListText.Change(was!, value.Json)))]);
            return true;

            // An object keeps what's round its fields, so each is changed by itself. Anything in a list goes with the list.
            void Look(string[] at, JsonElement value, FieldSchema schema)
            {
                if (value.ValueKind != JsonValueKind.Object)
                {
                    if (at.Length > 0 && Rewritten(value, schema, (text, field) => change(at[0], text, field)) is { } json)
                    {
                        changed.Add((at, json));
                    }

                    return;
                }

                foreach (var form in Forms(schema))
                {
                    int before = changed.Count;
                    foreach (var (name, member, field) in Fields(value, form))
                    {
                        Look([.. at, name], member, field);
                    }

                    if (changed.Count > before)
                    {
                        return;
                    }
                }
            }
        }
        catch (InvalidOperationException)
        {
            throw new CommandRefused($"{file} has a \\u escape in it for half a letter, with the other half missing. Fix it by hand first.");
        }
    }

    private IEnumerable<(string Text, FieldSchema Schema)> In(JsonElement value, FieldSchema schema) => Forms(schema).SelectMany(form => value.ValueKind switch
    {
        JsonValueKind.String => JsonValues.TextOf(value) is { } text ? [(text, form)] : [],
        JsonValueKind.Array when form.Items is { } items => value.EnumerateArray().SelectMany(item => In(item, items)),
        JsonValueKind.Object => Fields(value, form).SelectMany(field => In(field.Value, field.Schema)),
        _ => Enumerable.Empty<(string, FieldSchema)>(),
    });

    /// <summary>A value with the texts in it changed, or null when none was.</summary>
    private string? Rewritten(JsonElement value, FieldSchema schema, Func<string, FieldSchema, string?> change) =>
        Forms(schema).Select(form => RewrittenAs(value, form, change)).FirstOrDefault(json => json is not null);

    private string? RewrittenAs(JsonElement value, FieldSchema form, Func<string, FieldSchema, string?> change)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.String:
                return JsonValues.TextOf(value) is { } text && change(text, form) is { } other ? JsonValues.Text(other) : null;
            case JsonValueKind.Array when form.Items is { } items:
                var all = value.EnumerateArray().Select(item => (item, now: Rewritten(item, items, change))).ToList();
                return all.Exists(item => item.now is not null) ? JsonValues.List(all.Select(item => item.now ?? JsonValues.Spaced(item.item))) : null;
            case JsonValueKind.Object:
                var members = value.EnumerateObject()
                    .Select(member => (member, now: Field(form, member.Name) is { } field ? Rewritten(member.Value, field, change) : null))
                    .ToList();
                return members.Exists(member => member.now is not null)
                    ? JsonValues.Object(members.Select(member => (member.member.Name, member.now ?? JsonValues.Spaced(member.member.Value))))
                    : null;
            default:
                return null;
        }
    }

    /// <summary>The members of an object that its schema has as fields, each with its own schema.</summary>
    private static IEnumerable<(string Name, JsonElement Value, FieldSchema Schema)> Fields(JsonElement holder, FieldSchema schema)
    {
        foreach (var member in holder.EnumerateObject())
        {
            if (Field(schema, member.Name) is { } field)
            {
                yield return (member.Name, member.Value, field);
            }
        }
    }

    /// <summary>
    /// The schema of what an object has under a name. An entity in a scene can change a component inside the scene it
    /// places, such as <c>flame/pointLight</c>, which is written as that component is.
    /// </summary>
    private static FieldSchema? Field(FieldSchema schema, string name) =>
        schema.Says("patternProperties") is not null && ScenePath.ParentOf(name) is not null
            ? schema.Field(ScenePath.NameOf(name))
            : (schema.Names.Contains(name) ? null : schema.Entries) ?? schema.Field(name);

    /// <summary>
    /// The schema itself, and each way its value can be written. A way can have several of its own, as a component in a
    /// scene is either null or the component, which is written as a text or as an object.
    /// </summary>
    /// <param name="deep">How deep to look, as a schema whose ways lead back to itself has no end.</param>
    private static IEnumerable<FieldSchema> Forms(FieldSchema schema, int deep = 4) =>
        deep == 0 ? [schema] : schema.Ways.SelectMany(way => Forms(way, deep - 1)).Prepend(schema);
}
