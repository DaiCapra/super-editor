using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SuperEditor.Records;

/// <summary>What's typed to choose the rows of a <see cref="CatalogTable"/> by.</summary>
internal static partial class CatalogFilter
{
    /// <summary>What each word of a filter asks of a record, which has to fit them all.</summary>
    /// <param name="columns">Every column of the table, those that are hidden too.</param>
    public static IReadOnlyList<Func<ListedRecord, bool>> Tests(string filter, IReadOnlyList<CatalogColumn> columns) =>
        [.. filter.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Select(word => Test(word, columns))];

    /// <summary>What a word of the filter asks of a record.</summary>
    private static Func<ListedRecord, bool> Test(string word, IReadOnlyList<CatalogColumn> columns)
    {
        if (Comparison().Match(word) is { Success: true } asked && Named(asked.Groups[1].Value, columns) is { } column)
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

        return record => columns.Any(any => CatalogColumn.Text(any.Of(record).Value).Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The column a person means by its path or its title, with no spaces in it. It can be a hidden one.</summary>
    private static CatalogColumn? Named(string name, IReadOnlyList<CatalogColumn> columns) => columns.FirstOrDefault(column =>
        column.Path.Equals(name, StringComparison.OrdinalIgnoreCase) || column.Title.Replace(" ", "").Equals(name, StringComparison.OrdinalIgnoreCase));

    [GeneratedRegex("^([^<>=:]+)(<=|>=|<|>|=|:)(.+)$")]
    private static partial Regex Comparison();
}
