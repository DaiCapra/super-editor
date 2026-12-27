using Super.Ui;
using SuperEditor.Properties;

namespace SuperEditor.Forms;

/// <summary>A line to type a field's value in.</summary>
/// <param name="Shown">The value as text, which shows while nothing is typed.</param>
/// <param name="Read">What a typed text means.</param>
internal sealed record FieldText(FormField Field, FieldEdits Edits, string Shown, Func<FormField, string, TypedValue> Read) : UiView
{
    /// <summary>
    /// Whether Up and Down go to the field above and below, as in a block of numbers. The keys are then the field's
    /// alone, so it's emptied by Escape and shows faintly what it goes back to, which only suits one that can't be empty.
    /// </summary>
    public bool Moves { get; init; }

    /// <summary>Whether the value changes with every letter. A name of something waits until it's whole, as half of one names nothing.</summary>
    public bool Live { get; init; }

    protected override UiView Build()
    {
        var theme = Environment.Theme;
        var active = UseState(false);
        string text = Use(() => Edits.Typed(Field.Path)) ?? Shown;

        // A field that was just added has the keyboard from when it shows until Enter. That's asked once, as another view
        // would lose it.
        int entered = Use(() => Edits.Entered(Field.Path));
        bool wanted = UseState(Edits.Wants(Field.Path) ? entered : (int?)null).Value == entered;
        string prompt = Moves ? (text.Length > 0 ? Field.Label : Shown) : Field.Mixed ? FieldLook.Differs : Field.Schema.AllowsNull ? FieldLook.None : "";
        var field = new TextField(prompt, text, typed => Edits.Type(Field, typed, Read, Live))
        {
            OnSubmit = typed => Edits.Enter(Field, typed, Read, Live),

            // So that Escape gets to the editor, which gives up the edit.
            SharesKeys = !Moves,
            ClearsOnEscape = Moves,
        };

        // A text field shows the end of a text that's too long for it. While nobody types in it the start is drawn over
        // it, with dots when there's more.
        bool rests = !active.Value && text.Length > 0;
        var ink = theme.Colors.Foreground;
        var start = new Text(rests ? text : "").FontSize(theme.Small.FontSize).Foreground(ink).LineLimit(1).Padding(FieldLook.Inset, 0f);
        var input = new LeavableField(field, active, () => Edits.Leave(Field))
        {
            OnTake = keyboard => Edits.Take(Field, shares: !Moves, keyboard),
            SelectsAll = true,
        }
        .Id(FieldLook.Id(Field.Path));
        var line = (wanted ? input.DefaultFocus() : input)
            .Foreground(rests ? default : ink)
            .Overlay(start, Alignment.Leading);
        return FieldLook.Small(line, theme).Id(entered);
    }
}
