using SuperEditor.Files;
using SuperEditor.Records;

namespace SuperEditor.Commands;

/// <summary>
/// A value in a content record's file, as the record commands name one: the record's catalog and id, and a field's name
/// with a dotted path into it, such as <c>items/bread healing.amount</c>. The names are checked against the catalog's
/// schema. What a field is set to isn't, as the game's own validator says what's wrong with that.
/// </summary>
/// <param name="at">The keys that lead to the value from the top of the file.</param>
/// <param name="holders">The schema of what each of those keys is in: the record's for the first, and that field's for the next.</param>
public sealed class RecordValue(RecordedValues values, string file, string[] at, FieldSchema[] holders, string name)
{
    private const string IdKey = "id";
    private const string SchemaKey = "$schema";

    /// <summary>What an answer calls it, such as <c>items/bread: healing.amount</c>.</summary>
    public string Name { get; } = name;

    /// <summary>The field's own name, with the ones it's in, such as <c>healing.amount</c>.</summary>
    public string Field => string.Join('.', at);

    public bool IsSet => values.Get(file, at) is not null;

    /// <summary>Whether what it's in can't do without it, as it has no default.</summary>
    public bool IsRequired => holders[^1].Requires(at[^1]);

    /// <summary>Whether it's an entry of a dictionary. That has no default to go back to: without it there's just one less.</summary>
    public bool IsEntry => !holders[^1].Names.Contains(at[^1]);

    /// <summary>
    /// Takes the two arguments that name a value, of one record or of each in a list. It refuses a record that isn't
    /// there, and a field the schema doesn't have. The value itself needn't be there.
    /// </summary>
    public static IReadOnlyList<RecordValue> Next(CommandCall call)
    {
        var records = call.Records.FindAll(call.Arguments.NextNames());
        string value = call.Arguments.Next();
        var schemas = new Dictionary<string, FieldSchema>(StringComparer.Ordinal);
        return
        [
            .. records.Select(record =>
            {
                var schema = schemas.GetValueOrDefault(record.SchemaFile) ?? SchemaOf(call.Project, record);
                schemas[record.SchemaFile] = schema;
                string[] at = ValueAt(record, value);
                return new RecordValue(call.Values, record.File, at, Holders(record, schema, at), $"{record.Name}: {value}");
            }),
        ];
    }

    /// <summary>
    /// The command that sets a value in one record or several, for the parts of the window that change one. The value is
    /// named as it is here.
    /// </summary>
    public static string SetCommand(IReadOnlyList<RecordFile> records, string value, string json) => $"set {Named(records, value)} {json}";

    /// <summary>The command that takes a value out, so that its default holds again.</summary>
    public static string UnsetCommand(IReadOnlyList<RecordFile> records, string value) => $"unset {Named(records, value)}";

    /// <summary>
    /// Sets it, and says whether that changed anything. In a list over several lines, the items that stay keep their
    /// lines and comments.
    /// </summary>
    public bool Set(string json) =>
        values.Set(file, at, values.Get(file, at) is { } before ? JsonListText.Change(before, json) : json, Order());

    /// <summary>Removes it, and says whether it was there.</summary>
    public bool Remove() => values.Remove(file, at);

    /// <summary>The schema's order of the fields beside the first key of the path that isn't there yet, which is the one that's added.</summary>
    private IReadOnlyList<string>? Order()
    {
        int missing = Enumerable.Range(0, at.Length).FirstOrDefault(i => values.Get(file, at[..(i + 1)]) is null, -1);
        return missing < 0 ? null : holders[missing].Names;
    }

    private static string Named(IReadOnlyList<RecordFile> records, string value) =>
        $"{CommandArguments.Written([.. records.Select(record => record.Name)])} {CommandArguments.Written(value)}";

    private static string[] ValueAt(RecordFile record, string value)
    {
        string[] at = value.Split('.');
        if (at.Contains(""))
        {
            throw new CommandRefused($"{CommandArguments.Written(value)} doesn't name a field. A field of the record comes first and a dot goes before each name in it, such as healing.amount.");
        }

        return at[0] switch
        {
            IdKey => throw new CommandRefused($"Other records name {record.Name} by its id, so changing it here would break them. Use rename, which changes those too."),
            SchemaKey => throw new CommandRefused($"{SchemaKey} isn't one of the record's fields: it says which schema a text editor uses for the file. Change it by hand."),
            _ => at,
        };
    }

    private static FieldSchema[] Holders(RecordFile record, FieldSchema schema, string[] at)
    {
        var holders = new FieldSchema[at.Length];
        for (int i = 0; i < at.Length; i++)
        {
            holders[i] = schema;
            schema = schema.Field(at[i]) ?? throw NoField(record, schema.Names, at[..i], at[i]);
        }

        return holders;
    }

    /// <param name="holder">The keys that lead to what has no such field, or none for the record itself.</param>
    private static CommandRefused NoField(RecordFile record, IReadOnlyList<string> names, string[] holder, string name)
    {
        string held = holder.Length == 0 ? record.Name : string.Join('.', holder);
        return new CommandRefused(names.Count switch
        {
            0 when holder.Length == 0 => $"{held} has no field {name}. {record.SchemaFile} names no fields.",
            0 => $"{held} holds no fields, so there's no {name} in it. Set it as a whole.",
            1 => $"{held} has no field {name}. Its only field is {names[0]}.",
            _ => $"{held} has no field {name}. Its fields are {Wording.Listed(names)}.",
        });
    }

    /// <summary>The schema of a record, which is refused when it can't be read.</summary>
    public static FieldSchema SchemaOf(ProjectFolder project, RecordFile record)
    {
        var read = new SchemaFiles(project).Of(record.SchemaFile);
        string unknown = $"so which fields {record.Name} has isn't known.";
        return read.Schema ?? throw new CommandRefused(read.Problem is FileNotFoundException or DirectoryNotFoundException
            ? $"{record.SchemaFile} is gone, {unknown} Run the game from its source once, which writes it."
            : $"{record.SchemaFile} can't be read, {unknown} {read.Problem!.Message}");
    }
}
