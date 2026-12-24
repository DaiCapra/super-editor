using System.Text.Json;

namespace SuperEditor.Records;

/// <summary>A content record and where the project keeps it. The files are named by their paths from the project's folder.</summary>
/// <param name="Catalog">The name of its catalog, which is the folder's path from <c>content</c>, such as <c>items</c>.</param>
/// <param name="Id">What the record is called in its catalog, such as <c>axe</c>. Its file may be called something else.</param>
/// <param name="File">The file it's in, such as <c>content/items/axe.json</c>.</param>
/// <param name="SchemaFile">The file that says what its fields are, such as <c>content/.schemas/items.schema.json</c>.</param>
public sealed record RecordFile(string Catalog, string Id, string File, string SchemaFile)
{
    /// <summary>What a command calls the record, such as <c>items/axe</c>.</summary>
    public string Name => $"{Catalog}/{Id}";
}

/// <summary>A file in a catalog, as a list of them has it.</summary>
/// <param name="Readable">Whether it could be read as a record. One that couldn't has its file's name for an id.</param>
/// <param name="Values">What's in it, which is undefined when that can't be shown.</param>
/// <param name="Reading">Which reading of a file this is from. It's another number each time the file is read.</param>
public sealed record ListedRecord(RecordFile Record, bool Readable, JsonElement Values = default, int Reading = 0)
{
    /// <summary>Whether its values can be shown.</summary>
    public bool HasValues => Values.ValueKind == JsonValueKind.Object;

    /// <summary>Whether two are the same reading of the same record, which has the same values without looking at them.</summary>
    public bool Equals(ListedRecord? other) =>
        ReferenceEquals(this, other) || (other is not null && Reading == other.Reading && Readable == other.Readable && Record == other.Record);

    public override int GetHashCode() => HashCode.Combine(Record.File, Reading);

    /// <summary>Its name alone, as its values can be long.</summary>
    public override string ToString() => Record.Name;
}
