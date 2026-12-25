using System.Text.Json;
using SuperEditor.Records;

namespace SuperEditor.Forms;

/// <summary>
/// What a form edits, such as the selected record. The form knows it only by this, so records and an entity's transform
/// have the same one.
/// </summary>
public interface IFormSubject
{
    /// <summary>
    /// What the form shows now, such as a record's file, or null when it shows nothing to edit. Two that are equal are
    /// the same thing. The other members take one of these back, which may no longer be the one that shows.
    /// </summary>
    object? Shown { get; }

    /// <summary>What kind of thing shows, such as a catalog's schema. What's folded in one is folded in all of a kind.</summary>
    string Kind => "";

    /// <summary>Whether a field with this path can still be written, which it can't when what it's in is gone.</summary>
    bool Holds(object shown, string path);

    /// <summary>Whether what shows is several things with different values at a path. <see cref="Value"/> has none for it then.</summary>
    bool Mixed(object shown, string path) => false;

    /// <summary>The value the file has at a path now, or null when it has none.</summary>
    JsonElement? Value(object shown, string path);

    /// <summary>The command that sets the value at a path.</summary>
    string SetCommand(object shown, string path, string json);

    /// <summary>The command that takes the value at a path out, so that its default holds again.</summary>
    string UnsetCommand(object shown, string path);

    /// <summary>What was found wrong with the fields of what shows, each with the path of its field.</summary>
    IEnumerable<(string Path, string Text)> Problems => [];

    /// <summary>Reads what shows again, as a command has just run. One that keeps up by itself has nothing to do.</summary>
    void Reload()
    {
    }

    /// <summary>Every name a field that names something can have, such as the project's models.</summary>
    IReadOnlyList<string> Names(FieldSchema schema) => [];

    /// <summary>Another number each time <see cref="Referred"/> or <see cref="Users"/> may give something else.</summary>
    int References => 0;

    /// <summary>The record a field with this value names, or null when there's no single one that can be read.</summary>
    ReferredRecord? Referred(FieldSchema schema, string id) => null;

    /// <summary>How many records name this one.</summary>
    int Users(ReferredRecord record) => 0;
}

/// <summary>A record that a field names, to edit where it's named.</summary>
public sealed record ReferredRecord(RecordFile Record, FieldSchema Schema, JsonElement Values);
