using System.Text.Json;

namespace SuperEditor.Fields;

/// <summary>
/// One field as a form shows it. It never changes: a field with another value is another one, and two with the same value
/// are equal. So a view that's a record with one of these in it is built again only when there's something new to show.
/// </summary>
public interface IField
{
    /// <summary>What it can hold.</summary>
    IFieldSchema Schema { get; }

    /// <summary>What a person reads beside it, such as <c>Chop power</c>.</summary>
    string Label { get; }

    /// <summary>The id for the control, which no other field has. A part of the control can have one that starts with it.</summary>
    string Id { get; }

    /// <summary>What the file has for it or else the default. Null when there's neither, or no single one.</summary>
    JsonElement? Value { get; }

    /// <summary>Whether it's of several records that have different values for it. Setting it sets them all.</summary>
    bool Mixed { get; }

    /// <summary>Whether it's in a cell of a table, which has room for the value and nothing beside it.</summary>
    bool InCell { get; }

    /// <summary>
    /// Sets it to a value, written as JSON. That changes only the value's own lines in the file, and one undo takes it
    /// back. Setting the value it has already does nothing.
    /// </summary>
    void Set(string json);
}
