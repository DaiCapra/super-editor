using System.Text.Json;
using SuperEditor.Commands;

namespace SuperEditor.Records;

/// <summary>One field of the selected record, as the form shows it.</summary>
/// <param name="Path">What a command calls it, such as <c>healing.amount</c>.</param>
/// <param name="Label">What a person reads, such as <c>Amount</c>.</param>
/// <param name="Set">The value the file has for it, or null when it has none and the default holds.</param>
/// <param name="Required">Whether it has to be there, as it has no default.</param>
public sealed record FormField(string Path, string Label, FieldSchema Schema, JsonElement? Set, bool Required)
{
    /// <summary>What it is: the file's value or else the default. It's null when there's neither.</summary>
    public JsonElement? Value => Set ?? Schema.Default;

    /// <summary>Whether it is null, or nothing at all.</summary>
    public bool IsNull => Value is null or { ValueKind: JsonValueKind.Null };

    /// <summary>Whether it could be null in the file, and is that when nothing is typed in it.</summary>
    public bool AllowsNull => Schema.AllowsNull;

    /// <summary>
    /// Whether two are the same field with the same value. A file that's read again gives the same values as other
    /// objects, and only the fields whose text changed are to be built again.
    /// </summary>
    public bool Equals(FormField? other) => other is not null
        && Path == other.Path
        && Label == other.Label
        && ReferenceEquals(Schema, other.Schema)
        && Required == other.Required
        && Set?.GetRawText() == other.Set?.GetRawText();

    public override int GetHashCode() => Path.GetHashCode(StringComparison.Ordinal);
}

/// <summary>What a typed text means for a field: the JSON it becomes, or what's wrong with it. With neither, it's no edit.</summary>
public readonly record struct TypedValue(string? Json, string? Problem = null);

/// <summary>
/// What's being typed into the selected record's fields, and the command it becomes once it's done. Nothing is changed
/// here: a finished edit is one line of text for <see cref="ICommandRunner"/>, and the fields show what the file has
/// after it.
/// </summary>
public sealed class RecordEdits(RecordSession records, ICommandRunner commands)
{
    /// <summary>
    /// How many ticks a slider rests before where it is becomes a command. The interface keeps the mouse's button to
    /// itself while it drags a slider, so there's no telling when that lets go.
    /// </summary>
    private const int SliderRest = 24;

    private Edit? _edit;

    /// <summary>How many commands had run when the record was last read after one.</summary>
    private int _seen = commands.Revision;

    /// <summary>How many ticks a slider has been where it is.</summary>
    private int _rested;
    private Refusal? _refused;

    /// <summary>The path of the field that has the keyboard, or null when none has.</summary>
    private string? _active;

    /// <summary>The field that was last entered or given up, and how many times any was.</summary>
    private (string? Path, int Times) _entered;

    /// <summary>
    /// Another number each time a field is to be a new one, which lets go of the keyboard: after Enter, so that Ctrl+Z
    /// takes the edit back and doesn't go to the field.
    /// </summary>
    public int Entered(string path) => _entered.Path == path ? _entered.Times : 0;

    /// <summary>Whether a field has the keyboard, so the keys are no one else's.</summary>
    public bool Typing => _active is not null;

    /// <summary>What's typed into a field, or null for one that shows what the file has.</summary>
    public string? Typed(string path) => _edit?.Field.Path == path ? _edit.Text : null;

    /// <summary>Why the last edit of a field came to nothing, or null when there's nothing to say about it.</summary>
    public string? Refused(string path) => _refused?.Path == path ? _refused.Text : null;

    /// <summary>A field got the keyboard.</summary>
    public void Take(FormField field) => _active = field.Path;

    /// <summary>Takes what a field has in it now. It changes nothing before it's entered or the field is left.</summary>
    /// <param name="read">What a text means for this field.</param>
    public void Type(FormField field, string text, Func<FormField, string, TypedValue> read) => Begin(field, text, read, slid: false);

    /// <summary>Takes the number a slider is at. It becomes a command once it rests, so one drag is one undo.</summary>
    public void Slide(FormField field, string json)
    {
        _rested = 0;
        Begin(field, json, (_, text) => new TypedValue(text), slid: true);
    }

    /// <summary>Finishes what's being typed or slid now, such as before an undo, which is to take that back first.</summary>
    public void Settle() => Finish();

    /// <summary>Enter was pressed in a field, with this text in it.</summary>
    public void Enter(FormField field, string text, Func<FormField, string, TypedValue> read)
    {
        Type(field, text, read);
        Finish();
        LetGo(field.Path);
    }

    /// <summary>A field was left, which finishes what was typed there.</summary>
    public void Leave(FormField field)
    {
        if (_active == field.Path)
        {
            _active = null;
        }

        if (_edit is { Slid: false } edit && edit.Field.Path == field.Path)
        {
            Finish();
        }
    }

    /// <summary>Gives up what's being typed, and the field shows what the file has again.</summary>
    public void Cancel()
    {
        _edit = null;
        LetGo(_active);
    }

    /// <summary>Sets a field at once, as a toggle does.</summary>
    public void Set(FormField field, string json)
    {
        Finish();
        if (records.Open is { } open)
        {
            Send(open.Record, field, json);
        }
    }

    /// <summary>Takes a field out of the file, so that its default holds again.</summary>
    public void Reset(FormField field)
    {
        // What's typed there is given up with the value. Anywhere else it's finished.
        if (_edit?.Field.Path == field.Path)
        {
            _edit = null;
        }

        Finish();
        if (records.Open is { } open)
        {
            Run(open.Record, field.Path, RecordValue.UnsetCommand(open.Record, field.Path));
        }
    }

    /// <summary>
    /// Keeps up with what happened outside the form, once a tick. An edit of a record that no longer shows is finished,
    /// as is a slider's once it rests, a refusal is forgotten once a command has worked, and
    /// the record is read again after a command from elsewhere, such as an undo.
    /// </summary>
    public void Follow()
    {
        if (_edit is { } edit && (!Shows(edit.Record) || (edit.Slid && ++_rested > SliderRest)))
        {
            Finish();
        }

        if (_active is not null && !(records.Showing && records.Open is { Problem: null }))
        {
            _active = null;
        }

        if (_refused is { } refused && (!Shows(refused.Record) || (commands.Revision != refused.Revision && commands.Last is { Ok: true })))
        {
            _refused = null;
        }

        if (_seen != commands.Revision)
        {
            Reload();
        }
    }

    private void Reload()
    {
        _seen = commands.Revision;
        records.Reload();
    }

    private bool Shows(RecordFile record) => records.Showing && records.Open?.Record.File == record.File;

    private void LetGo(string? path)
    {
        _active = null;
        _entered = (path, _entered.Times + 1);
    }

    private void Begin(FormField field, string text, Func<FormField, string, TypedValue> read, bool slid)
    {
        // A click in another field and the first key there can come at once, before the first field has said it was left.
        if (_edit is { } other && other.Field.Path != field.Path)
        {
            Finish();
        }

        if (records.Open is { } open)
        {
            _edit = new Edit(open.Record, field, text, read, slid);
            _refused = null;
        }
    }

    private void Finish()
    {
        if (_edit is not { } edit)
        {
            return;
        }

        _edit = null;
        var typed = edit.Read(edit.Field, edit.Text);
        if (typed.Problem is { } problem)
        {
            _refused = new Refusal(edit.Record, edit.Field.Path, problem, commands.Revision);
        }
        else if (typed.Json is { } json)
        {
            Send(edit.Record, edit.Field, json);
        }
    }

    /// <summary>Sends a value the field doesn't have already, whether the file or the default gives it that.</summary>
    private void Send(RecordFile record, FormField field, string json)
    {
        if (!JsonValues.Same(field.Value?.GetRawText(), json))
        {
            Run(record, field.Path, RecordValue.SetCommand(record, field.Path, json));
        }
    }

    private void Run(RecordFile record, string path, string command)
    {
        var result = commands.Run(command);
        _refused = result.Ok ? null : new Refusal(record, path, result.Text, commands.Revision);
        Reload();
    }

    private sealed record Edit(RecordFile Record, FormField Field, string Text, Func<FormField, string, TypedValue> Read, bool Slid);

    private sealed record Refusal(RecordFile Record, string Path, string Text, int Revision);
}
