using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Records;

namespace SuperEditor.Forms;

/// <summary>
/// What's being typed into a form's fields, and the command it becomes once it's done. Nothing is changed here: a
/// finished edit is one line of text for <see cref="ICommandRunner"/>, and the fields show what the file has after it.
/// The form keeps this and not the fields, so an edit isn't lost when its field goes away, as it does when something
/// else is selected.
/// </summary>
public sealed class FieldEdits(IFormSubject subject, ICommandRunner commands, FormFolds? folds = null)
{
    /// <summary>
    /// How many ticks a slider rests before where it is becomes a command. The interface keeps the mouse's button to
    /// itself while it drags a slider, so there's no telling when that lets go.
    /// </summary>
    private const int SliderRest = 24;

    private readonly FormFolds _folds = folds ?? new FormFolds();

    /// <summary>The records that are open where they're named: in what, in which field, and which one.</summary>
    private readonly HashSet<(object Shown, string Path, string Id)> _unfolded = [];

    private Edit? _edit;

    /// <summary>How many commands had run when the subject was last read after one.</summary>
    private int _seen = commands.Revision;

    /// <summary>How many ticks a slider has been where it is.</summary>
    private int _rested;
    private Refusal? _refused;

    /// <summary>The path of the field that has the keyboard and shares its keys, or null when none has.</summary>
    private string? _active;

    /// <summary>The path of a field that's to have the keyboard as soon as it's there, or null.</summary>
    private string? _wanted;

    /// <summary>The field that was last entered or given up, and how many times any was.</summary>
    private (string? Path, int Times) _entered;

    /// <summary>
    /// Another number each time a field is to be a new one, which lets go of the keyboard: after Enter, so that Ctrl+Z
    /// takes the edit back and doesn't go to the field.
    /// </summary>
    public int Entered(string path) => _entered.Path == path ? _entered.Times : 0;

    /// <summary>Whether a field that leaves its keys to the editor too has the keyboard, so the keys are no one else's.</summary>
    public bool Typing => _active is not null;

    /// <summary>What's typed into a field, or null for one that shows what the file has.</summary>
    public string? Typed(string path) => _edit?.Field.Path == path ? _edit.Text : null;

    /// <summary>Why the last edit on a field's row came to nothing, or null when there's nothing to say about it.</summary>
    public string? Refused(string path) => _refused?.Path == path ? _refused.Text : null;

    /// <summary>Why the last edit came to nothing when it was on one of these fields, or on something inside one.</summary>
    public string? RefusedIn(IEnumerable<string> paths) =>
        _refused is { } refused && paths.Any(path => refused.Path == path || refused.Path.StartsWith(path + ".", StringComparison.Ordinal) || refused.Path.StartsWith(path + "[", StringComparison.Ordinal) || refused.Path.StartsWith(path + ">", StringComparison.Ordinal))
            ? refused.Text
            : null;

    /// <summary>Whether a group, or a field with others inside it, is folded away.</summary>
    public bool Folded(string part) => _folds.Folded(subject.Kind, part);

    /// <summary>Folds a part away or opens it again. What's being typed is finished first, as its field may go.</summary>
    public void Fold(string part)
    {
        Finish();
        _folds.Toggle(subject.Kind, part);
    }

    /// <summary>Another number each time the record that a field names may be another than it was.</summary>
    public int References => subject.References;

    /// <summary>The record a field names, or null when it names none that can be edited here. A record that's open this way opens no others.</summary>
    public ReferredRecord? Referred(FormField field) =>
        field is { Target: null, Schema.Kind: "ref" } && IdIn(field) is { } id ? subject.Referred(field.Schema, id) : null;

    /// <summary>How many records name this one.</summary>
    public int Users(ReferredRecord record) => subject.Users(record);

    /// <summary>Whether the record a field names is open under it. None is until a person opens it.</summary>
    public bool Unfolded(FormField field) => Opened(field) is { } opened && _unfolded.Contains(opened);

    /// <summary>Opens the record a field names under it, or closes it again.</summary>
    public void Unfold(FormField field)
    {
        Finish();
        if (Opened(field) is { } opened && !_unfolded.Remove(opened))
        {
            _unfolded.Add(opened);
        }
    }

    /// <summary>Whether a field is to have the keyboard when it appears, as the one for an item that was just added is.</summary>
    public bool Wants(string path) => _wanted == path;

    /// <summary>Whether the field is of several things that have different values for it.</summary>
    public bool Mixed(string path) => subject.Shown is { } shown && subject.Mixed(shown, path);

    /// <summary>Every name a field that names something can have.</summary>
    public IReadOnlyList<string> Names(FieldSchema schema) => subject.Names(schema);

    /// <summary>A field got the keyboard.</summary>
    /// <param name="shares">Whether its keys get to the editor too, which then has to leave them alone.</param>
    public void Take(FormField field, bool shares)
    {
        _active = shares ? field.Path : null;
        _wanted = null;
    }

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
        if (subject.Shown is { } shown)
        {
            Send(shown, field, json);
        }
    }

    /// <summary>Puts an item after the last one of a list, and gives its field the keyboard.</summary>
    public void Append(FormField list, string json)
    {
        Finish();
        if (subject.Shown is { } shown)
        {
            int count = Now(shown, list) is { ValueKind: JsonValueKind.Array } items ? items.GetArrayLength() : 0;
            var item = list.Item(count);
            Send(shown, item, json);
            _wanted = _refused is null ? item.Path : null;
        }
    }

    /// <summary>Puts an item of a list in another place, and the ones between the two move along by one.</summary>
    public void Move(FormField list, int from, int to)
    {
        Finish();
        if (subject.Shown is { } shown && (Now(shown, list) ?? list.Schema.Default) is { ValueKind: JsonValueKind.Array } now)
        {
            List<string> items = [.. now.EnumerateArray().Select(JsonValues.Spaced)];
            if (from >= 0 && from < items.Count && to >= 0 && to < items.Count)
            {
                string moved = items[from];
                items.RemoveAt(from);
                items.Insert(to, moved);
                Send(shown, list, JsonValues.List(items));
            }
        }
    }

    /// <summary>Takes a field out of the file, so that its default holds again, or an item out of its list.</summary>
    public void Reset(FormField field)
    {
        // What's typed there is given up with the value. Anywhere else it's finished.
        if (_edit?.Field.Path == field.Path)
        {
            _edit = null;
        }

        Finish();
        if (subject.Shown is not { } shown)
        {
            return;
        }

        if (field.Part is null)
        {
            Run(shown, field.Path, subject.UnsetCommand(On(shown, field), field.Named));
        }
        else
        {
            Send(shown, field, null);
        }
    }

    /// <summary>
    /// Keeps up with what happened outside the form, once a tick. An edit of something that no longer shows is finished,
    /// as is a slider's once it rests, a refusal is forgotten once a command has worked, and what shows is read again
    /// after a command from elsewhere, such as an undo.
    /// </summary>
    public void Follow()
    {
        if (_edit is { } edit && (!Shows(edit.Shown) || (edit.Slid && ++_rested > SliderRest)))
        {
            Finish();
        }

        if (subject.Shown is null)
        {
            _active = null;
        }

        if (_refused is { } refused && (!Shows(refused.Shown) || (commands.Revision != refused.Revision && commands.Last is { Ok: true })))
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
        subject.Reload();
    }

    /// <summary>What a field is of, for the subject.</summary>
    private static object On(object shown, FormField field) => field.Target?.Shown ?? shown;

    private bool IsMixed(object shown, FormField field) => field.Part is null && subject.Mixed(On(shown, field), field.Named);

    private static string? IdIn(FormField field) =>
        field.Value is { ValueKind: JsonValueKind.String } value ? JsonValues.TextOf(value.GetRawText()) : null;

    /// <summary>What says that a field's record is open. An item of a list can move, so it goes by the list.</summary>
    private (object Shown, string Path, string Id)? Opened(FormField field) =>
        subject.Shown is { } shown && IdIn(field) is { } id ? (shown, field.Part is { Key: null, Holder: var list } ? list.Path : field.Path, id) : null;

    private bool Shows(object shown) => shown.Equals(subject.Shown);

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

        if (subject.Shown is { } shown)
        {
            _edit = new Edit(shown, field, text, read, slid);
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
        if (!subject.Holds(On(edit.Shown, edit.Field), edit.Field.Named))
        {
            return;
        }

        // An empty field says that they differ, and it's no value for them all.
        bool mixed = IsMixed(edit.Shown, edit.Field);
        if (mixed && edit.Text.Length == 0)
        {
            return;
        }

        // What's typed is compared with what the file has by now, which may be something else than when it was begun.
        var typed = edit.Read(edit.Field with { Set = Now(edit.Shown, edit.Field), Mixed = mixed }, edit.Text);
        if (typed.Problem is { } problem)
        {
            _refused = new Refusal(edit.Shown, edit.Field.Row, problem, commands.Revision);
        }
        else if (typed.Json is { } json)
        {
            Send(edit.Shown, edit.Field, json);
        }
    }

    /// <summary>What the file has for a field now, whatever the form last showed.</summary>
    private JsonElement? Now(object shown, FormField field) =>
        field.Part is { } part ? part.In(Now(shown, part.Holder) ?? part.Holder.Schema.Default) : subject.Value(On(shown, field), field.Named);

    /// <summary>
    /// Sends a value the field doesn't have already, whether the file or the default gives it that. A part is sent with
    /// the rest of its holder as the file has it now, so a change to that since the form last showed it is kept.
    /// </summary>
    /// <param name="json">The value, or null to take a part out.</param>
    private void Send(object shown, FormField field, string? json)
    {
        var now = Now(shown, field) ?? field.Schema.Default;
        if (json is not null && !IsMixed(shown, field) && JsonValues.Same(now?.GetRawText(), json))
        {
            return;
        }

        if (field.Part is { } part)
        {
            if (part.With(Now(shown, part.Holder) ?? part.Holder.Schema.Default, json) is { } whole)
            {
                Send(shown, part.Holder, whole);
            }
        }
        else if (json is not null)
        {
            Run(shown, field.Path, subject.SetCommand(On(shown, field), field.Named, json));
        }
    }

    private void Run(object shown, string path, string command)
    {
        var result = commands.Run(command);
        _refused = result.Ok ? null : new Refusal(shown, path, result.Text, commands.Revision);
        Reload();
    }

    private sealed record Edit(object Shown, FormField Field, string Text, Func<FormField, string, TypedValue> Read, bool Slid);

    private sealed record Refusal(object Shown, string Path, string Text, int Revision);
}
