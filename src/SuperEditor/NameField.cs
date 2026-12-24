using Super.Ui;
using SuperEditor.Properties;

namespace SuperEditor;

/// <summary>
/// The field a name is typed in, in its row of a list. It has the keyboard from when it shows. Enter takes the name and
/// so does leaving the field. Escape empties it, so that nothing is left to take, and the list's keys end it.
/// </summary>
/// <param name="Name">The name there is now, which shows while the field is empty.</param>
/// <param name="FieldId">The id of the field.</param>
internal sealed record NameField(NameEdits Edits, string Name, string FieldId) : UiView
{
    protected override UiView Build()
    {
        Edits.Shows = true;
        var field = new TextField(Name, Use(() => Edits.Typed), Edits.Type)
        {
            SharesKeys = true,
            ClearsOnEscape = true,
            OnSubmit = Edits.Enter,
        };
        return new LeavableField(field, UseState(false), Edits.Leave)
            .Id(FieldId)
            .DefaultFocus()
            .SmallControls(Environment.Theme, height: 20f, fontSize: 13f, inset: 4.5f);
    }
}
