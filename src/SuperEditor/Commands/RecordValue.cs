using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Records;

namespace SuperEditor.Commands;

/// <summary>
/// A value in a content record's file, as the record commands name one: the record's catalog and id, and a field's name
/// with a dotted path into it, such as <c>items/bread healing.amount</c>. The names are checked against the catalog's
/// schema. What a field is set to isn't, as the game's own validator says what's wrong with that.
/// </summary>
public sealed class RecordValue
{
    private const string IdKey = "id";
    private const string SchemaKey = "$schema";

    private readonly IProjectValues _values;
    private readonly string _file;
    private readonly string[] _at;

    /// <summary>The schema of what each key of the path is in: the record's for the first, and that field's for the next.</summary>
    private readonly FieldSchema[] _holders;

    private RecordValue(IProjectValues values, string file, string[] at, FieldSchema[] holders, string name)
    {
        _values = values;
        _file = file;
        _at = at;
        _holders = holders;
        Name = name;
    }

    /// <summary>What an answer calls it, such as <c>items/bread: healing.amount</c>.</summary>
    public string Name { get; }

    public bool IsSet => _values.Get(_file, _at) is not null;

    /// <summary>Whether what it's in can't do without it, as it has no default.</summary>
    public bool IsRequired => _holders[^1].Requires(_at[^1]);

    /// <summary>Whether it's an entry of a dictionary. That has no default to go back to: without it there's just one less.</summary>
    public bool IsEntry => !_holders[^1].Names.Contains(_at[^1]);

    /// <summary>
    /// Takes the two arguments that name a value. It refuses a record that isn't there, and a field the schema doesn't
    /// have. The value itself needn't be there.
    /// </summary>
    public static RecordValue Next(CommandCall call)
    {
        var record = new RecordFolder(call.Project).Find(call.Arguments.Next());
        return Of(call, record, call.Arguments.Next());
    }

    /// <summary>The command that sets a value, for the parts of the window that change one. The value is named as it is here.</summary>
    public static string SetCommand(RecordFile record, string value, string json) => $"set {Named(record, value)} {json}";

    /// <summary>The command that takes a value out, so that its default holds again.</summary>
    public static string UnsetCommand(RecordFile record, string value) => $"unset {Named(record, value)}";

    /// <summary>The value of a record under a dotted name, which is refused when the schema has no such field.</summary>
    public static RecordValue Of(CommandCall call, RecordFile record, string value)
    {
        string[] at = ValueAt(record, value);
        return new RecordValue(call.Values, record.File, at, Holders(record, SchemaOf(call.Project, record), at), $"{record.Name}: {value}");
    }

    /// <summary>
    /// Sets it, and says whether that changed anything. In a list over several lines, the items that stay keep their
    /// lines and comments.
    /// </summary>
    public bool Set(string json) =>
        _values.Set(_file, _at, _values.Get(_file, _at) is { } before ? JsonListText.Change(before, json) : json, Order());

    /// <summary>Removes it, and says whether it was there.</summary>
    public bool Remove() => _values.Remove(_file, _at);

    /// <summary>The schema's order of the fields beside the first key of the path that isn't there yet, which is the one that's added.</summary>
    private IReadOnlyList<string>? Order()
    {
        for (int i = 0; i < _at.Length; i++)
        {
            if (_values.Get(_file, _at[..(i + 1)]) is null)
            {
                return _holders[i].Names;
            }
        }

        return null;
    }

    private static string Named(RecordFile record, string value) =>
        $"{CommandArguments.Written(record.Name)} {CommandArguments.Written(value)}";

    private static string[] ValueAt(RecordFile record, string value)
    {
        string[] at = value.Split('.');
        if (at.Contains(""))
        {
            throw new CommandRefused($"{CommandArguments.Written(value)} doesn't name a field. A field of the record comes first and a dot goes before each name in it, such as healing.amount.");
        }

        return at[0] switch
        {
            IdKey => throw new CommandRefused($"Other records name {record.Name} by its id, so changing it here would break them. Change it by hand, along with the records that name it."),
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

    private static FieldSchema SchemaOf(ProjectFolder project, RecordFile record)
    {
        string unknown = $"so which fields {record.Name} has isn't known.";
        try
        {
            return FieldSchema.Read(TextFiles.Read(project.FileOf(record.SchemaFile)));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            throw new CommandRefused($"{record.SchemaFile} is gone, {unknown} Run the game from its source once, which writes it.");
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            throw new CommandRefused($"{record.SchemaFile} can't be read, {unknown} {exception.Message}");
        }
    }
}
