using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using SuperEditor.Commands;
using SuperEditor.Forms;

namespace SuperEditor.Records;

/// <summary>One column of the table: a field of the records, or one inside another.</summary>
/// <param name="Path">What a command calls it, such as <c>healing.amount</c>. The first column has the ids and is <c>id</c>.</param>
public sealed record CatalogColumn(string Path, string Title, FieldSchema? Schema)
{
    /// <summary>Whether it has numbers, which read best along the right.</summary>
    public bool IsNumber => Schema?.IsOnly("integer", "number") == true;

    /// <summary>What a record has for it: what its file says or else the default, and which of the two it is.</summary>
    public (JsonElement? Value, bool IsDefault) Of(JsonElement record)
    {
        JsonElement? at = record;
        foreach (string name in Path.Split('.'))
        {
            at = at is { ValueKind: JsonValueKind.Object } holder && holder.TryGetProperty(name, out var inside) ? inside : null;
        }

        return at is null ? (Schema?.Default, true) : (at, false);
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
public sealed partial class CatalogTable(RecordSession records)
{
    /// <summary>How deep into objects there are columns. Anything deeper shows in the cell of what it's in.</summary>
    private const int Deepest = 3;

    private (int Revision, string? Catalog, string Filter, string? Sorted, bool Descending) _made = (-1, null, "", null, false);
    private FieldSchema? _schema;
    private IReadOnlyList<CatalogColumn> _columns = [];
    private IReadOnlyList<ListedRecord> _rows = [];

    /// <summary>What's typed to choose rows by. Each word has to be in a row, and one such as <c>weight&gt;2</c> asks about one field.</summary>
    public string Filter { get; set; } = "";

    /// <summary>The path of the column the rows are sorted by, or null for the order of the ids.</summary>
    public string? Sorted { get; private set; }

    public bool Descending { get; private set; }

    public IReadOnlyList<CatalogColumn> Columns
    {
        get
        {
            Make();
            return _columns;
        }
    }

    /// <summary>The rows that fit the filter, in the order they show.</summary>
    public IReadOnlyList<ListedRecord> Rows
    {
        get
        {
            Make();
            return _rows;
        }
    }

    /// <summary>Sorts by a column, or the other way round when it's sorted by that already, and by id after that.</summary>
    public void SortBy(string path)
    {
        (Sorted, Descending) = Sorted != path ? (path, false) : Descending ? (null, false) : (path, true);
    }

    private void Make()
    {
        var wanted = (records.ListRevision, records.Catalog, Filter, Sorted, Descending);
        if (wanted == _made)
        {
            return;
        }

        var schema = records.CatalogSchema;
        if (schema != _schema || _columns.Count == 0)
        {
            _schema = schema;
            _columns = [new CatalogColumn("id", "Id", null), .. schema is null ? [] : ColumnsOf(schema, "", "", 1)];
        }

        // What was sorted by in one catalog may be no column of another.
        var sorted = _columns.FirstOrDefault(column => column.Path == Sorted);
        IEnumerable<ListedRecord> rows = records.InCatalog;
        foreach (var fits in Filter.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(Test))
        {
            rows = rows.Where(row => row.Values.ValueKind == JsonValueKind.Object && fits(row.Values));
        }

        if (sorted is not null)
        {
            var keyed = rows.Select(row => (Row: row, Key: row.Values.ValueKind == JsonValueKind.Object ? sorted.Of(row.Values).Value : null)).ToList();

            // A record with no value comes last whichever way it goes.
            var order = keyed.OrderBy(row => CatalogColumn.Text(row.Key).Length == 0);
            rows = (Descending ? order.ThenByDescending(row => row.Key, ByValue.Instance) : order.ThenBy(row => row.Key, ByValue.Instance)).Select(row => row.Row);
        }

        _rows = [.. rows];
        _made = wanted;
    }

    private static IEnumerable<CatalogColumn> ColumnsOf(FieldSchema schema, string holder, string title, int depth)
    {
        foreach (string name in schema.Names.Where(name => (depth > 1 || name != "id") && !name.Contains('.')))
        {
            var field = schema.Field(name)!;
            string label = field.Title ?? FieldForm.Spoken(name);
            label = title.Length == 0 ? label : $"{title} {char.ToLowerInvariant(label[0])}{label[1..]}";
            if (depth < Deepest && field.IsOnly("object") && field.Names.Count > 0)
            {
                foreach (var inside in ColumnsOf(field, $"{holder}{name}.", label, depth + 1))
                {
                    yield return inside;
                }
            }
            else
            {
                yield return new CatalogColumn(holder + name, label, field);
            }
        }
    }

    /// <summary>What a word of the filter asks of a record.</summary>
    private Func<JsonElement, bool> Test(string word)
    {
        if (Comparison().Match(word) is { Success: true } asked && Named(asked.Groups[1].Value) is { } column)
        {
            string how = asked.Groups[2].Value;
            string what = asked.Groups[3].Value;
            bool isNumber = double.TryParse(what.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double number);
            return record =>
            {
                var value = column.Of(record).Value;
                string text = CatalogColumn.Text(value);
                double? has = value is { ValueKind: JsonValueKind.Number } found ? found.GetDouble() : null;
                return how switch
                {
                    ":" => text.Contains(what, StringComparison.OrdinalIgnoreCase),
                    "=" => has is not null && isNumber ? has == number : text.Equals(what, StringComparison.OrdinalIgnoreCase),
                    _ when has is null || !isNumber => false,
                    "<" => has < number,
                    ">" => has > number,
                    "<=" => has <= number,
                    _ => has >= number,
                };
            };
        }

        return record => _columns.Any(any => CatalogColumn.Text(any.Of(record).Value).Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The column a person means by its path or its title, with no spaces in it.</summary>
    private CatalogColumn? Named(string name) => _columns.FirstOrDefault(column =>
        column.Path.Equals(name, StringComparison.OrdinalIgnoreCase) || column.Title.Replace(" ", "").Equals(name, StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex("^([^<>=:]+)(<=|>=|<|>|=|:)(.+)$")]
    private static partial Regex Comparison();

    /// <summary>Numbers by size and anything else as people order names, with the numbers first where a file mixes them.</summary>
    private sealed class ByValue : IComparer<JsonElement?>
    {
        public static ByValue Instance { get; } = new();

        public int Compare(JsonElement? one, JsonElement? other) => (one, other) switch
        {
            ({ ValueKind: JsonValueKind.Number } first, { ValueKind: JsonValueKind.Number } second) => first.GetDouble().CompareTo(second.GetDouble()),
            ({ ValueKind: JsonValueKind.Number }, _) => -1,
            (_, { ValueKind: JsonValueKind.Number }) => 1,
            _ => RecordSession.ById.Compare(CatalogColumn.Text(one), CatalogColumn.Text(other)),
        };
    }
}
