using Super.Ui;

namespace SuperEditor.Properties;

/// <summary>
/// A text field that also says when it's left: by a click anywhere else in the window, an arrow key that goes to another
/// control, or an Escape in an empty field. Super's own text field tells only of what's typed and of Enter.
/// </summary>
/// <param name="Active">Whether the field has the keyboard, for the view round it to show. This is what sets it.</param>
internal sealed record LeavableField(TextField Field, State<bool> Active, Action OnLeave) : UiView
{
    /// <summary>What happens when the field gets the keyboard. It's given whether the field still has it, which also says so of one that's gone.</summary>
    public Action<State<bool>>? OnTake { get; init; }

    /// <summary>
    /// Whether all of the text is selected when the field gets the keyboard, by a click or by a key such as Tab, so that
    /// what's typed next takes its place. A click in a field that has the keyboard already puts the caret there.
    /// </summary>
    public bool SelectsAll { get; init; }

    protected override UiView Build()
    {
        // The field's body is made here and not by Super, so whether it has the keyboard is read by this view too, which
        // is then built again when that changes.
        var body = Field.Body;
        object keys = Keys(body);
        var keyboard = Keyboard(keys);
        bool active = keyboard.Value;
        if (Active.Value != active)
        {
            Active.Value = active;
            if (active)
            {
                if (SelectsAll)
                {
                    SelectAll(keys);
                }

                OnTake?.Invoke(keyboard);
            }
            else
            {
                OnLeave();
            }
        }

        return body;
    }

    /// <summary>
    /// What Super keeps on the field's body for the keyboard. The body's type isn't public, so this finds it by name, and
    /// a Super that has renamed it stops here instead of losing what was typed.
    /// </summary>
    private static object Keys(UiView body) => body.GetType().GetProperty("Keys")?.GetValue(body) ?? throw Moved("focus");

    /// <summary>Whether the field has the keyboard, which Super sets.</summary>
    private static State<bool> Keyboard(object keys) => keys.GetType().GetProperty("Focused")?.GetValue(keys) as State<bool> ?? throw Moved("focus");

    /// <summary>
    /// Selects all of the field's text, as Ctrl+A does. Super puts the caret at the end of a field that gets the keyboard,
    /// or where it was clicked, before this view is built again, so this is what stays.
    /// </summary>
    private static void SelectAll(object keys)
    {
        object? text = keys.GetType().GetProperty("Text")?.GetValue(keys);
        object? edit = text?.GetType().GetProperty("Edit")?.GetValue(text);
        object? all = edit?.GetType().GetMethod("SelectAll", Type.EmptyTypes)?.Invoke(edit, null);
        var apply = text?.GetType().GetMethod("Apply");
        if (all is null || apply is null)
        {
            throw Moved("selection");
        }

        // The text is the same, so nothing is owed to the game, and the list stays empty.
        apply.Invoke(text, [all, new List<Action>()]);
    }

    private static InvalidOperationException Moved(string what) =>
        new($"This version of Super keeps a text field's {what} somewhere else, so LeavableField has to look for it there.");
}
