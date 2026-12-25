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

    protected override UiView Build()
    {
        // The field's body is made here and not by Super, so whether it has the keyboard is read by this view too, which
        // is then built again when that changes.
        var body = Field.Body;
        var keyboard = Keyboard(body);
        bool active = keyboard.Value;
        if (Active.Value != active)
        {
            Active.Value = active;
            if (active)
            {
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
    /// Whether the field has the keyboard, which Super sets on the field's body. The body's type isn't public, so this
    /// finds it by name, and a Super that has renamed it stops here instead of losing what was typed.
    /// </summary>
    private static State<bool> Keyboard(UiView body)
    {
        object? keys = body.GetType().GetProperty("Keys")?.GetValue(body);
        return keys?.GetType().GetProperty("Focused")?.GetValue(keys) as State<bool>
            ?? throw new InvalidOperationException("This version of Super keeps a text field's focus somewhere else, so LeavableField has to look for it there.");
    }
}
