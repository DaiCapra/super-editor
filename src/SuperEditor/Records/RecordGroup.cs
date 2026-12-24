using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Files;

namespace SuperEditor.Records;

/// <summary>The records that are selected, all of one catalog. Two with the same records are the same group.</summary>
public sealed record RecordGroup(IReadOnlyList<RecordFile> Records)
{
    public bool Equals(RecordGroup? other) => other is not null && Records.SequenceEqual(other.Records);

    public override int GetHashCode() => Records.Count == 0 ? 0 : HashCode.Combine(Records.Count, Records[0]);
}

/// <summary>What several records have in common, for a form that shows them as one.</summary>
/// <param name="Values">An object with the values that are the same in all of them.</param>
/// <param name="Mixed">The paths of the fields that aren't, such as <c>healing.amount</c>.</param>
public sealed record CommonValues(JsonElement Values, IReadOnlySet<string> Mixed)
{
    /// <summary>Compares records field by field. One that leaves a field out has its default.</summary>
    public static CommonValues Of(FieldSchema schema, IReadOnlyList<JsonElement> records)
    {
        var mixed = new HashSet<string>(StringComparer.Ordinal);
        string common = Common(schema, records, "", mixed);
        using var read = JsonDocument.Parse(common, JsonFiles.DocumentOptions);
        return new CommonValues(read.RootElement.Clone(), mixed);
    }

    private static string Common(FieldSchema schema, IReadOnlyList<JsonElement> holders, string holder, HashSet<string> mixed)
    {
        var members = new List<(string Name, string Json)>();
        foreach (string name in schema.Names.Concat(holders[0].EnumerateObject().Select(member => member.Name)).Distinct())
        {
            var field = schema.Field(name);
            JsonElement?[] set = [.. holders.Select(record => record.TryGetProperty(name, out var value) ? value : (JsonElement?)null)];
            JsonElement?[] all = [.. set.Select(value => value ?? field?.Default)];
            string? first = all[0]?.GetRawText();
            if (all.All(value => JsonValues.Same(value?.GetRawText(), first)))
            {
                if (set.FirstOrDefault(value => value is not null) is { } there)
                {
                    members.Add((name, there.GetRawText()));
                }
            }
            else if (field is { Names.Count: > 0 } && all.All(value => value is { ValueKind: JsonValueKind.Object }))
            {
                members.Add((name, Common(field, [.. all.Select(value => value!.Value)], $"{holder}{name}.", mixed)));
            }
            else
            {
                mixed.Add(holder + name);
            }
        }

        // A value in a file can end in a comment, which would hide what comes after it on one line.
        return $"{{{string.Join(",\n", members.Select(member => $"{JsonValues.Text(member.Name)}: {member.Json}"))}\n}}";
    }
}
