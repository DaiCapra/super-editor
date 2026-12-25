using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;

namespace SuperEditor.Records;

/// <summary>One column of the table: a field of the records, or one inside another.</summary>
/// <param name="Path">What a command calls it, such as <c>healing.amount</c>. The first column has the ids and is <c>id</c>.</param>
/// <param name="Holder">What the field is one of: the record, or the object it's inside. Null for the ids, as <paramref name="Schema"/> is.</param>
public sealed record CatalogColumn(string Path, string Title, FieldSchema? Schema, FieldSchema? Holder)
{
    /// <summary>Whether it has numbers, which read best along the right.</summary>
    public bool IsNumber => Schema?.IsOnly("integer", "number") == true;

    /// <summary>What a record has for it: what its file says or else the default, and which of the two it is. One whose values can't be shown has nothing.</summary>
    public (JsonElement? Value, bool IsDefault) Of(ListedRecord record) =>
        !record.HasValues ? (null, false) : RecordSession.At(record.Values, Path) is { } set ? (set, false) : (Schema?.Default, true);

    /// <summary>
    /// What a record's cell edits, or null when it only shows the value: one that takes more than a line, that doesn't
    /// apply now, or that's inside an object the record hasn't got. The form beside the table has those.
    /// </summary>
    /// <param name="editors">What the project's fields are edited with.</param>
    public FormField? Field(ListedRecord record, FieldEditors editors)
    {
        int dot = Path.LastIndexOf('.');
        if (Schema is null || Holder is null || !record.HasValues || editors.For(Schema)?.IsOneValue != true
            || (dot < 0 ? record.Values : RecordSession.At(record.Values, Path[..dot])) is not { ValueKind: JsonValueKind.Object } values)
        {
            return null;
        }

        // The file is in the path, so what's typed here is no other field's, such as the form's for the same value.
        var target = new FieldTarget(record.Record, record.Record.File + ">");
        var field = new FormField(target.Prefix + Path, Title, Schema, RecordSession.At(record.Values, Path), Holder.Requires(Path[(dot + 1)..])) { Of = target };
        return FieldForm.Applies(field, Holder, values) ? field : null;
    }

    /// <summary>The text a cell shows for a value, which is empty for none.</summary>
    public static string Text(JsonElement? value) => value switch
    {
        null or { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => "",
        { ValueKind: JsonValueKind.String } text => text.GetString()!,
        { ValueKind: JsonValueKind.True } => "Yes",
        { ValueKind: JsonValueKind.False } => "No",
        { ValueKind: JsonValueKind.Array } list => string.Join(", ", list.EnumerateArray().Select(item => item.ValueKind == JsonValueKind.Object ? JsonValues.OneLine(item) : Text(item))),
        { } other => JsonValues.OneLine(other),
    };
}

/// <summary>
/// The records of one catalog as a table: a row for each and a column for each field, sorted and filtered as a person
/// asked. It's worked out again only when the records or what was asked for change.
/// </summary>
/// <param name="edits">What's typed in the form of the selected record, which has what's typed in its cells too.</param>
public sealed partial class CatalogTable(RecordSession records, FieldEdits edits)
{
    /// <summary>How deep into objects there are columns. Anything deeper shows in the cell of what it's in.</summary>
    private const int Deepest = 3;

    /// <summary>What the rows and columns were last made for, or null when both are to be made again.</summary>
    private (int Revision, string? Catalog, string Filter, string? Sorted, bool Descending)? _made;
    private FieldSchema? _schema;
    private IReadOnlyList<CatalogColumn> _all = [];
    private IReadOnlyList<CatalogColumn> _columns = [];
    private IReadOnlyList<ListedRecord> _rows = [];

    /// <summary>What's typed to choose rows by. Each word has to be in a row, and one such as <c>weight&gt;2</c> asks about one field.</summary>
    public string Filter { get; set; } = "";

    /// <summary>The path of the column the rows are sorted by, or null for the order of the ids.</summary>
    public string? Sorted { get; private set; }

    public bool Descending { get; private set; }

    /// <summary>What's typed in the cells.</summary>
    public FieldEdits Edits => edits;

    /// <summary>The columns that show.</summary>
    public IReadOnlyList<CatalogColumn> Columns => Made().Columns;

    /// <summary>Every column but the ids, which always show. Those a person hid are here too.</summary>
    public IEnumerable<CatalogColumn> Choices => Made().All.Skip(1);

    /// <summary>Why the last edit in a cell came to nothing, or null.</summary>
    public string? Refused => records.Selected is { } file ? edits.Refused(file, inside: true) : null;

    /// <summary>The rows that fit the filter, in the order they show.</summary>
    public IReadOnlyList<ListedRecord> Rows => Made().Rows;

    /// <summary>The files of the rows, in the order they show.</summary>
    public string[] Files => [.. Rows.Select(row => row.Record.File)];

    /// <summary>Sorts by a column, or the other way round when it's sorted by that already, and by id after that.</summary>
    public void SortBy(string path)
    {
        (Sorted, Descending) = Sorted != path ? (path, false) : Descending ? (null, false) : (path, true);
    }

    /// <summary>Hides a column or shows it again, in every run until it's changed back. What's hidden is kept with what's folded in the forms.</summary>
    public void Toggle(CatalogColumn column)
    {
        edits.Fold(Part(column));
        _made = null;
    }

    /// <summary>What a hidden column is to <see cref="FormFolds"/>.</summary>
    private static string Part(CatalogColumn column) => "column:" + column.Path;

    private (IReadOnlyList<CatalogColumn> All, IReadOnlyList<CatalogColumn> Columns, IReadOnlyList<ListedRecord> Rows) Made()
    {
        var wanted = (records.ListRevision, records.Catalog, Filter, Sorted, Descending);
        if (wanted == _made)
        {
            return (_all, _columns, _rows);
        }

        var schema = records.CatalogSchema;
        if (schema != _schema || _made is null)
        {
            _schema = schema;
            _all = [new CatalogColumn("id", "Id", null, null), .. schema is null ? [] : ColumnsOf(schema, "", "", 1)];
            _columns = [.. _all.Where(column => !edits.Folded(Part(column)))];
        }

        var tests = Filter.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(Test).ToList();
        var rows = records.InCatalog.Where(row => tests.All(fits => row.HasValues && fits(row)));

        // What was sorted by in one catalog may be no column of another, and one that's hidden sorts nothing until it's back.
        if (_columns.FirstOrDefault(column => column.Path == Sorted) is { } sorted)
        {
            JsonElement? Key(ListedRecord row) => sorted.Of(row).Value;

            // A record with no value comes last whichever way it goes.
            var order = rows.OrderBy(row => CatalogColumn.Text(Key(row)).Length == 0);
            rows = Descending ? order.ThenByDescending(Key, ByValue) : order.ThenBy(Key, ByValue);
        }

        _rows = [.. rows];
        _made = wanted;
        return (_all, _columns, _rows);
    }

    private static IEnumerable<CatalogColumn> ColumnsOf(FieldSchema schema, string holder, string title, int depth) => schema.Names
        .Where(name => (depth > 1 || name != "id") && !name.Contains('.'))
        .SelectMany(name =>
        {
            var field = schema.Field(name)!;
            string label = FieldForm.LabelOf(name, field);
            label = title.Length == 0 ? label : $"{title} {char.ToLowerInvariant(label[0])}{label[1..]}";
            return depth < Deepest && field.IsOnly("object") && field.Names.Count > 0
                ? ColumnsOf(field, $"{holder}{name}.", label, depth + 1)
                : [new CatalogColumn(holder + name, label, field, schema)];
        });

    /// <summary>What a word of the filter asks of a record.</summary>
    private Func<ListedRecord, bool> Test(string word)
    {
        if (Comparison().Match(word) is { Success: true } asked && Named(asked.Groups[1].Value) is { } column)
        {
            string how = asked.Groups[2].Value;
            string what = asked.Groups[3].Value;
            double? wanted = double.TryParse(what.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? number : null;
            return record =>
            {
                var value = column.Of(record).Value;
                string text = CatalogColumn.Text(value);
                double? has = value is { ValueKind: JsonValueKind.Number } found ? found.GetDouble() : null;

                // Less and more are only for two numbers, and false when either is none.
                return how switch
                {
                    ":" => text.Contains(what, StringComparison.OrdinalIgnoreCase),
                    "=" => has is not null && wanted is not null ? has == wanted : text.Equals(what, StringComparison.OrdinalIgnoreCase),
                    "<" => has < wanted,
                    ">" => has > wanted,
                    "<=" => has <= wanted,
                    _ => has >= wanted,
                };
            };
        }

        return record => _all.Any(any => CatalogColumn.Text(any.Of(record).Value).Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The column a person means by its path or its title, with no spaces in it. It can be a hidden one.</summary>
    private CatalogColumn? Named(string name) => _all.FirstOrDefault(column =>
        column.Path.Equals(name, StringComparison.OrdinalIgnoreCase) || column.Title.Replace(" ", "").Equals(name, StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex("^([^<>=:]+)(<=|>=|<|>|=|:)(.+)$")]
    private static partial Regex Comparison();

    /// <summary>Numbers by size and anything else as people order names, with the numbers first where a file mixes them.</summary>
    private static readonly Comparer<JsonElement?> ByValue = Comparer<JsonElement?>.Create((one, other) => (one, other) switch
    {
        ({ ValueKind: JsonValueKind.Number } first, { ValueKind: JsonValueKind.Number } second) => first.GetDouble().CompareTo(second.GetDouble()),
        ({ ValueKind: JsonValueKind.Number }, _) => -1,
        (_, { ValueKind: JsonValueKind.Number }) => 1,
        _ => HierarchyRows.ByName.Compare(CatalogColumn.Text(one), CatalogColumn.Text(other)),
    });
}
