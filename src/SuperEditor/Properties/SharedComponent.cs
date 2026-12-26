using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Records;

namespace SuperEditor.Properties;

/// <summary>
/// One component of several entities as a single one: the values that are the same in all of them, and the paths of the
/// fields that aren't. An entity that leaves a field out has its default there, which is another one where the scene it
/// places gives it that.
/// </summary>
/// <param name="Values">An object with the values that are the same and that any of the entities writes.</param>
/// <param name="Defaults">The same for the values they have without writing any.</param>
/// <param name="Mixed">The paths of the fields that differ, from the component on, such as <c>falloff.start</c>.</param>
internal sealed record SharedComponent(JsonElement Values, JsonElement Defaults, IReadOnlySet<string> Mixed)
{
    /// <param name="fields">The component of each entity, as a field with the others in it.</param>
    public static SharedComponent Of(IReadOnlyList<FormField> fields)
    {
        var mixed = new HashSet<string>(StringComparer.Ordinal);
        var (values, defaults) = Common([.. fields.Select(field => (field.Schema, field.Set))], "", mixed);
        return new SharedComponent(JsonFiles.Parse(values), JsonFiles.Parse(defaults), mixed);
    }

    private static (string Values, string Defaults) Common(IReadOnlyList<(FieldSchema Schema, JsonElement? Set)> holders, string at, HashSet<string> mixed)
    {
        var values = new List<(string, string)>();
        var defaults = new List<(string, string)>();
        var written = holders.SelectMany(holder => holder.Set is { ValueKind: JsonValueKind.Object } set ? set.EnumerateObject().Select(member => member.Name) : []);
        foreach (string name in holders[0].Schema.Names.Concat(written).Distinct())
        {
            var schemas = holders.Select(holder => holder.Schema.Field(name)).ToList();
            var set = holders.Select(holder => In(holder.Set, name)).ToList();
            var normal = schemas.Select(schema => schema?.Default).ToList();
            var all = set.Zip(normal, (value, without) => value ?? without).ToList();
            bool sameSchema = schemas.All(schema => ReferenceEquals(schema, schemas[0]));
            bool same = AllSame(all);

            // Two objects with nothing written in them can still have other defaults inside.
            if (schemas[0] is { Names.Count: > 0 } && !(same && sameSchema) && all.All(value => value is { ValueKind: JsonValueKind.Object }))
            {
                var inside = Common([.. schemas.Zip(all, (schema, value) => (schema!, value))], $"{at}{name}.", mixed);
                Add(values, set.Any(value => value is not null) ? inside.Values : null);
                Add(defaults, normal.All(value => value is not null) ? inside.Defaults : null);
                continue;
            }

            Add(defaults, AllSame(normal) ? Text(normal[0]) : null);
            if (same)
            {
                Add(values, Text(set.FirstOrDefault(value => value is not null)));
            }
            else
            {
                mixed.Add(at + name);
            }

            void Add(List<(string, string)> members, string? json)
            {
                if (json is not null)
                {
                    members.Add((name, json));
                }
            }
        }

        return (JsonValues.Object(values), JsonValues.Object(defaults));
    }

    private static JsonElement? In(JsonElement? holder, string name) =>
        holder is { ValueKind: JsonValueKind.Object } known && known.TryGetProperty(name, out var value) ? value : null;

    private static bool AllSame(List<JsonElement?> values) => values.All(value => JsonValues.Same(value?.GetRawText(), values[0]?.GetRawText()));

    /// <summary>A value without the comments its file has in it, which would hide what comes after them on one line.</summary>
    private static string? Text(JsonElement? value) => value is { } known ? JsonValues.Spaced(known) : null;
}
