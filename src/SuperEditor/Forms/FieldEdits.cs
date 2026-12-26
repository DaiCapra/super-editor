using System.Text.Json;
using Super;
using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.SceneView;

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
    private int _editorsSet;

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

    /// <summary>Whether the field that last got the keyboard still has it.</summary>
    private State<bool>? _keyboard;

    /// <summary>Whether Enter was pressed in a field just now. The field has let go of the keyboard by the time the editor sees that key.</summary>
    private bool _submitted;

    /// <summary>The path of a field that's to have the keyboard as soon as it's there, or null.</summary>
    private string? _wanted;

    /// <summary>The paths of an entry of a dictionary before and after its key was changed just now, or null.</summary>
    private (string Was, string Now)? _renamed;

    /// <summary>The field that was last entered or given up, and how many times any was.</summary>
    private (string? Path, int Times) _entered;

    /// <summary>
    /// Another number each time a field is to be a new one, which lets go of the keyboard: after Enter, so that Ctrl+Z
    /// takes the edit back and doesn't go to the field.
    /// </summary>
    public int Entered(string path) => _entered.Path == path ? _entered.Times : 0;

    /// <summary>What's typed into a field, or null for one that shows what the file has.</summary>
    public string? Typed(string path) => _edit?.Field.Path == path ? _edit.Text : null;

    /// <summary>Whether a field shows its default, as the file has no value for it and none is typed.</summary>
    public bool IsDefault(FormField field) => field.Set is null && Typed(field.Path) is null;

    /// <summary>
    /// What's wrong on a field's row: why the last edit there came to nothing, or else what a check of the content found.
    /// Null when there's nothing to say about it.
    /// </summary>
    /// <param name="inside">Whether what's wrong with anything inside the field counts too.</param>
    public string? Refused(string path, bool inside = false) => Problem(path, inside).Text;

    /// <summary>What <see cref="Refused"/> says, with the command that fixes it. An edit that came to nothing has none.</summary>
    public (string? Path, string? Text, string? Fix) Problem(string path, bool inside) =>
        (_refused is { } refused ? subject.Problems.Prepend((refused.Path, refused.Text, null)) : subject.Problems)
        .FirstOrDefault(problem => inside ? IsIn(problem.Path, path) : problem.Path == path);

    /// <summary>Runs the command that fixes a problem. One that's refused says why in the log, as any does, and the problem stays.</summary>
    public void Fix(string command)
    {
        Settle();
        if (commands.Run(command).Ok)
        {
            subject.Fixed();
        }
    }

    /// <summary>Whether a group, or a field with others inside it, is folded away.</summary>
    public bool Folded(string part) => _folds.Folded(subject.Kind, part);

    /// <summary>Folds a part away or opens it again. What's being typed is finished first, as its field may go.</summary>
    public void Fold(string part)
    {
        Settle();
        _folds.Toggle(subject.Kind, part);
    }

    /// <summary>What the form is of, for what the fields that name something ask of it.</summary>
    public IFormSubject Subject => subject;

    /// <summary>
    /// What the fields are edited with. Without the ones of a project, it's the editor's own. They change when the
    /// project's own have been built again.
    /// </summary>
    public FieldEditors Editors
    {
        get;
        set
        {
            field = value;
            _editorsSet++;
        }
    } = FieldEditors.Own;

    /// <summary>
    /// Changes when a field may have another editor than before: when the editors were set, and when one of a project's
    /// threw at a field. A view that asks for a field's editor reads this too, so that it asks again.
    /// </summary>
    public (int Set, int Failures) EditorsStamp => (_editorsSet, Editors.Failures);

    /// <summary>What shows a model that can be picked, or null for names alone.</summary>
    public ModelPreview? Preview { get; init; }

    /// <summary>The record a field names, or null when it names none that can be edited here. A record that's open this way opens no others.</summary>
    public ReferredRecord? Referred(FormField field) =>
        field is { Target: null, Schema.Kind: "ref" } && JsonValues.TextOf(field.Value) is { } id ? subject.Referred(field.Schema, id) : null;

    /// <summary>Whether the record a field names is open under it. None is until a person opens it.</summary>
    public bool Unfolded(FormField field) => _unfolded.Count > 0 && Opened(field) is { } opened && _unfolded.Contains(opened);

    /// <summary>Opens the record a field names under it, or closes it again.</summary>
    public void Unfold(FormField field)
    {
        Settle();
        if (Opened(field) is { } opened)
        {
            _unfolded.SymmetricExceptWith([opened]);
        }
    }

    /// <summary>Whether a field is to have the keyboard when it appears, as the one for an item that was just added is.</summary>
    public bool Wants(string path) => _wanted == path;

    /// <summary>Whether the field is of several things that have different values for it.</summary>
    public bool Mixed(string path) => subject.Shown is { } shown && subject.Mixed(shown, path);

    /// <summary>A field got the keyboard.</summary>
    /// <param name="shares">Whether its keys get to the editor too, which then has to leave them alone.</param>
    /// <param name="keyboard">Whether it still has it.</param>
    public void Take(FormField field, bool shares, State<bool> keyboard)
    {
        _keyboard = keyboard;
        _active = shares ? field.Path : null;

        // Going from a key to what's under it changes the key first, and the field is then another one.
        _wanted = _renamed is { } renamed && IsIn(field.Path, renamed.Was) ? renamed.Now + field.Path[renamed.Was.Length..] : null;
    }

    /// <summary>Takes what a field has in it now. It changes nothing before it's entered or the field is left.</summary>
    /// <param name="read">What a text means for this field.</param>
    /// <param name="slid">Whether a slider gave it, which isn't left as a field is.</param>
    public void Type(FormField field, string text, Func<FormField, string, TypedValue> read, bool slid = false)
    {
        // A click in another field and the first key there can come at once, before the first field has said it was left.
        if (_edit?.Field.Path != field.Path)
        {
            Settle();
        }

        if (subject.Shown is { } shown)
        {
            _edit = new Edit(shown, field, text, read, slid);
            _rested = 0;
            _refused = null;
        }
    }

    /// <summary>Takes the number a slider is at. It becomes a command once it rests, so one drag is one undo.</summary>
    public void Slide(FormField field, string json) => Type(field, json, (_, text) => new TypedValue(text), slid: true);

    /// <summary>Finishes what's being typed or slid now, such as before an undo, which is to take that back first.</summary>
    public void Settle()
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
            if (edit.Field.Part is { IsKey: true, Holder: var dictionary })
            {
                _renamed = (edit.Field.Row, dictionary.Inside(edit.Text.Trim()).Path);
            }
        }
    }

    /// <summary>Enter was pressed in a field, with this text in it.</summary>
    public void Enter(FormField field, string text, Func<FormField, string, TypedValue> read)
    {
        Type(field, text, read);
        Settle();
        LetGo(field.Path);
        _submitted = true;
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
            Settle();
        }
    }

    /// <summary>Whether the keys belong to a field that shares them with the editor. Escape then gives up what's typed there, and does nothing else.</summary>
    public bool TakesKeys(Input input)
    {
        bool typing = _active is not null;
        if (typing && input.Pressed(Key.Escape))
        {
            _edit = null;
            LetGo(_active);
        }

        return typing || _submitted;
    }

    /// <summary>Sets a field at once, as a toggle does, or takes it out for null.</summary>
    public void Set(FormField field, string? json)
    {
        Settle();
        if (subject.Shown is { } shown)
        {
            Send(shown, field, json);
        }
    }

    /// <summary>The JSON that a field names a file with, or one more item of a list does. It's null for a file that's nothing to it.</summary>
    public string? Dropped(FormField field, CarriedFile file) =>
        subject.NameOf(field.Schema.Items ?? field.Schema, file) is { } name ? JsonValues.Text(name) : null;

    /// <summary>Has a field name a file that was dropped on it, or puts that after the last item of a list. The keyboard stays where it is.</summary>
    public void Drop(FormField field, CarriedFile file)
    {
        if (Dropped(field, file) is not { } json)
        {
            return;
        }

        if (field.Schema.Items is null)
        {
            Set(field, json);
        }
        else
        {
            Add(field, now => now.Item(now.Count), json);
        }
    }

    /// <summary>Puts an item after the last one of a list, and gives its field the keyboard.</summary>
    public void Append(FormField list, string json) => Append(list, now => now.Item(now.Count), json);

    /// <summary>Puts an entry after the last one of a dictionary, and gives its field the keyboard.</summary>
    public void Append(FormField dictionary, string key, string json) => Append(dictionary, now => now.Inside(key), json);

    /// <summary>Puts an item of a list in another place, and the ones between the two move along by one.</summary>
    public void Move(FormField list, int from, int to)
    {
        Settle();
        if (subject.Shown is { } shown)
        {
            var items = FieldPart.ItemsOf(Current(shown, list));
            if (Math.Min(from, to) >= 0 && Math.Max(from, to) < items.Count)
            {
                string moved = items[from];
                items.RemoveAt(from);
                items.Insert(to, moved);
                Send(shown, list, JsonValues.List(items));
            }
        }
    }

    /// <summary>Takes all there is at a path out of the file, such as a component. What's typed for something in it is given up.</summary>
    public void Remove(string path)
    {
        if (_edit is { } edit && IsIn(edit.Field.Path, path))
        {
            _edit = null;
        }

        Settle();
        if (subject.Shown is { } shown)
        {
            Run(shown, path, subject.Command(shown, path, null));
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

        Set(field, null);
    }

    /// <summary>
    /// Keeps up with what happened outside the form, once a tick. An edit of something that no longer shows is finished,
    /// as is a slider's once it rests, a refusal is forgotten once a command has worked, and what shows is read again
    /// after a command from elsewhere, such as an undo.
    /// </summary>
    public void Follow()
    {
        _renamed = null;
        _submitted = false;
        if (_edit is { } edit && (!Shows(edit.Shown) || (edit.Slid && ++_rested > SliderRest)))
        {
            Settle();
        }

        // A field that's gone, such as one in a table's row that was scrolled away, can't say that it was left.
        if (_keyboard is { Value: false })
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

    /// <summary>Whether a path is this field's or that of something inside it.</summary>
    private static bool IsIn(string path, string field) => path == field || (path.StartsWith(field, StringComparison.Ordinal) && path[field.Length] is '.' or '[' or '>');

    /// <summary>What a field is of, for the subject.</summary>
    private static object On(object shown, FormField field) => field.Target?.Shown ?? shown;

    private bool IsMixed(object shown, FormField field) => field.Part is null && subject.Mixed(On(shown, field), field.Named);

    private void Append(FormField holder, Func<FormField, FormField> part, string json) => _wanted = Add(holder, part, json);

    /// <summary>Puts one more thing in a list or a dictionary, and gives the path of its field, or null when it was refused.</summary>
    private string? Add(FormField holder, Func<FormField, FormField> part, string json)
    {
        Settle();
        if (subject.Shown is not { } shown)
        {
            return null;
        }

        var added = part(holder with { Set = Now(shown, holder) });
        Send(shown, added, json);
        return _refused is null ? added.Path : null;
    }

    /// <summary>What says that a field's record is open. An item of a list can move, so its place doesn't count.</summary>
    private (object Shown, string Path, string Id)? Opened(FormField field) =>
        subject.Shown is { } shown && JsonValues.TextOf(field.Value) is { } id ? (shown, FormFolds.Unplaced(field.Path), id) : null;

    private bool Shows(object shown) => shown.Equals(subject.Shown);

    private void LetGo(string? path)
    {
        _active = null;
        _entered = (path, _entered.Times + 1);
    }

    /// <summary>What the file has for a field now, whatever the form last showed.</summary>
    private JsonElement? Now(object shown, FormField field) =>
        field.Part is { } part ? part.In(Current(shown, part.Holder)) : subject.Value(On(shown, field), field.Named);

    /// <summary>What a field is now, whether the file or the default gives it that.</summary>
    private JsonElement? Current(object shown, FormField field) => Now(shown, field) ?? field.Schema.Default;

    /// <summary>
    /// Sends a value the field doesn't have already. A part is sent with the rest of its holder as the file has it now,
    /// so a change to that since the form last showed it is kept. What a project's own editor sends may not be JSON, which
    /// the command then refuses.
    /// </summary>
    /// <param name="json">The value, or null to take it out.</param>
    private void Send(object shown, FormField field, string? json)
    {
        if (json is not null && !IsMixed(shown, field) && JsonValues.IsValue(json) && JsonValues.Same(Current(shown, field)?.GetRawText(), json))
        {
            return;
        }

        if (field.Part is { } part)
        {
            if (part.With(Current(shown, part.Holder), json) is { } whole)
            {
                Send(shown, part.Holder, whole);
            }
        }
        else
        {
            Run(shown, field.Path, subject.Command(On(shown, field), field.Named, json));
        }
    }

    /// <summary>Runs a command, and keeps why it was refused for the row of the field at this path.</summary>
    private void Run(object shown, string path, string command)
    {
        var result = commands.Run(command);
        _refused = result.Ok ? null : new Refusal(shown, path, result.Text, commands.Revision);
        Reload();
    }

    private sealed record Edit(object Shown, FormField Field, string Text, Func<FormField, string, TypedValue> Read, bool Slid);

    private sealed record Refusal(object Shown, string Path, string Text, int Revision);
}
