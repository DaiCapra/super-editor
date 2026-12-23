using System.Globalization;
using System.Numerics;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Scenes;

namespace SuperEditor.Properties;

/// <summary>One of the nine numbers of a transform: which of its values it's in, such as <c>position</c>, and which axis it's for, from 0.</summary>
internal readonly record struct TransformNumber(string Value, int Axis)
{
    /// <summary>The axes by name, in the order a value's three numbers are written.</summary>
    public const string Axes = "xyz";

    /// <summary>The id of its field, such as <c>transform.position.x</c>.</summary>
    public string Id => $"{SceneTransform.Component}.{Value}.{Axes[Axis]}";
}

/// <summary>
/// What's being typed into the selected entity's transform, and the command it becomes once it's done. Nothing is
/// changed here: a finished edit is one line of text for <see cref="ICommandRunner"/>, and the fields show what the
/// file has after it. The panel keeps this and not the fields, so an edit isn't lost when its field goes away, as it
/// does when another entity is selected.
/// </summary>
internal sealed class TransformEdits(SceneSession session, ICommandRunner commands)
{
    private readonly State<Edit?> _edit = new(null);
    private readonly State<Refusal?> _refused = new(null);
    private readonly State<int> _entered = new(0);

    /// <summary>
    /// Rises with each Enter. The fields are new ones when it does, which lets go of the keyboard, so Ctrl+Z takes the
    /// edit back and doesn't go to the field.
    /// </summary>
    public int Entered => _entered.Value;

    /// <summary>What a command had to say when it didn't do what it was asked, or null when there's nothing to say.</summary>
    public string? Refused => _refused.Value?.Text;

    /// <summary>What's typed into a number's field, or null for a field that shows what the file has.</summary>
    public string? Typed(TransformNumber number) => _edit.Value is { } edit && edit.Number == number ? edit.Text : null;

    /// <summary>Takes what a number's field has in it now. It changes nothing before it's entered or the field is left.</summary>
    public void Type(TransformNumber number, string text)
    {
        // A click in another field and the first key there can come at once, before the first field has said it was left.
        if (_edit.Value is { } other && other.Number != number)
        {
            Finish(other);
        }

        if (session is { Name: { } scene, Selected: { } entity })
        {
            _edit.Value = new Edit(scene, entity, number, text);
        }
    }

    /// <summary>Enter was pressed in a number's field, with this text in it.</summary>
    public void Enter(TransformNumber number, string text)
    {
        Type(number, text);
        Leave(number);
        _entered.Value++;
    }

    /// <summary>A number's field was left, which finishes what was typed there.</summary>
    public void Leave(TransformNumber number)
    {
        if (_edit.Value is { } edit && edit.Number == number)
        {
            Finish(edit);
        }
    }

    /// <summary>Gives the selected entity a transform with nothing in it.</summary>
    public void AddTransform()
    {
        if (session is { Name: { } scene, Selected: { } entity })
        {
            Set(scene, entity, SceneTransform.Component, "{}");
        }
    }

    /// <summary>
    /// Keeps up with what happened outside the panel. An edit of an entity that isn't the selected one any more is
    /// finished, and what a command refused is forgotten once a command has worked or another entity is selected.
    /// </summary>
    /// <param name="leave">Whether the fields have lost the keyboard to something else, which finishes an edit too.</param>
    public void Follow(bool leave = false)
    {
        if (_edit.Value is { } edit && (leave || edit.Entity != session.Selected || Numbers(edit) is null))
        {
            Finish(edit);
        }

        if (_refused.Value is { } refused && (refused.Entity != session.Selected || commands.Last is { Ok: true }))
        {
            _refused.Value = null;
        }
    }

    /// <summary>
    /// The number a text says, or null when it says none. Many keyboards have a comma on the number pad, so a comma is
    /// a decimal point in a text that has no other.
    /// </summary>
    private static float? Parse(string text)
    {
        string plain = text.Contains('.') ? text : text.Replace(',', '.');
        return float.TryParse(plain, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) && float.IsFinite(number) ? number : null;
    }

    /// <summary>
    /// Sends what was typed when it's a number the file doesn't have already. The two numbers beside it are the file's as
    /// they are now, so a change to one of them since the typing began is kept.
    /// </summary>
    private void Finish(Edit edit)
    {
        _edit.Value = null;
        if (Parse(edit.Text) is not { } number || Numbers(edit) is not { } numbers || numbers[edit.Number.Axis] == number)
        {
            return;
        }

        numbers[edit.Number.Axis] = number;
        Set(edit.Scene, edit.Entity, $"{SceneTransform.Component}.{edit.Number.Value}", SceneTransform.Json(numbers));
    }

    /// <summary>The three numbers an edit is one of, as the file has them, or null when they aren't there any more.</summary>
    private Vector3? Numbers(Edit edit) =>
        edit.Scene == session.Name && session.Scene?.Find(edit.Entity) is { } entity && SceneTransform.Values(entity) is { } transform
            ? transform.Named(edit.Number.Value)
            : null;

    private void Set(string scene, string entity, string value, string json)
    {
        var result = commands.Run(SceneValue.SetCommand(scene, entity, value, json));
        _refused.Value = result.Ok ? null : new Refusal(entity, result.Text);
    }

    private sealed record Edit(string Scene, string Entity, TransformNumber Number, string Text);

    private sealed record Refusal(string Entity, string Text);
}
