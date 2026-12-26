using System.Text.Json;
using SuperEditor.Browser;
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

    /// <summary>Whether a field with this path can still be written, which it can't when what it's in is gone. A subject that doesn't say leaves that to the command.</summary>
    bool Holds(object shown, string path) => true;

    /// <summary>Whether what shows is several things with different values at a path. <see cref="Value"/> has none for it then.</summary>
    bool Mixed(object shown, string path) => false;

    /// <summary>The value the file has at a path now, or null when it has none.</summary>
    JsonElement? Value(object shown, string path);

    /// <summary>The command that sets the value at a path, or takes it out for null so that its default holds again.</summary>
    string Command(object shown, string path, string? json);

    /// <summary>
    /// Whether the fields stay the same ones when the value at a path is set. Where they don't, setting it while it's
    /// typed would take the keyboard from its field, so that waits until the field is left.
    /// </summary>
    bool Stays(object shown, string path) => true;

    /// <summary>Whether every step of a drag is sent, as to a running game, and not only where it ends.</summary>
    bool TakesEachStep => false;

    /// <summary>The same for the value at a path, where that isn't the same for all of them.</summary>
    bool TakesEachStepOf(object shown, string path) => TakesEachStep;

    /// <summary>Shows what a value would look like while it's dragged, with no file changed, or ends that for null.</summary>
    void Try(object shown, string path, string? json)
    {
    }

    /// <summary>What was found wrong with the fields of what shows, each with the path of its field and the command that fixes it, or null for none.</summary>
    IEnumerable<(string Path, string Text, string? Fix)> Problems => [];

    /// <summary>A command that fixes one of the problems has worked.</summary>
    void Fixed()
    {
    }

    /// <summary>Reads what shows again, as a command has just run. One that keeps up by itself has nothing to do.</summary>
    void Reload()
    {
    }

    /// <summary>Every name a field that names something can have, such as the project's models.</summary>
    IReadOnlyList<string> Names(FieldSchema schema) => [];

    /// <summary>What a field with this schema calls a file, or null when it can't name that one.</summary>
    string? NameOf(FieldSchema schema, CarriedFile file) => null;

    /// <summary>Another number each time <see cref="Referred"/> or <see cref="Users"/> may give something else.</summary>
    int References => 0;

    /// <summary>The record a field with this value names, or null when there's no single one that can be read.</summary>
    ReferredRecord? Referred(FieldSchema schema, string id) => null;

    /// <summary>How many records name this one.</summary>
    int Users(ReferredRecord record) => 0;
}

/// <summary>A record that a field names, to edit where it's named.</summary>
public sealed record ReferredRecord(RecordFile Record, FieldSchema Schema, JsonElement Values);
