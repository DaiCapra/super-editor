using Super.Ui;
using SuperEditor.Properties;

namespace SuperEditor;

/// <summary>What keeps a name while it's typed in a list, such as the hierarchy.</summary>
public interface INameEdits
{
    /// <summary>The name as it's typed so far.</summary>
    string Typed { get; }

    /// <summary>The field is there to type in.</summary>
    void Shows();

    /// <summary>Takes what the field has in it now.</summary>
    void Type(string name);

    /// <summary>Enter was pressed with this in the field. A name that's refused stays there to be changed.</summary>
    void Enter(string name);

    /// <summary>The field was left, which takes the name as Enter does. One that's refused is let go.</summary>
    void Leave();
}

/// <summary>
/// The field a name is typed in, in its row of a list. It has the keyboard from when it shows. Enter takes the name and
/// so does leaving the field. Escape empties it, so that nothing is left to take, and the list's keys end it.
/// </summary>
/// <param name="Name">The name there is now, which shows while the field is empty.</param>
/// <param name="FieldId">The id of the field.</param>
internal sealed record NameField(INameEdits Edits, string Name, string FieldId) : UiView
{
    private const float Height = 20f;

    protected override UiView Build()
    {
        Edits.Shows();
        var theme = Environment.Theme;
        var field = new TextField(Name, Use(() => Edits.Typed), Edits.Type)
        {
            SharesKeys = true,
            ClearsOnEscape = true,
            OnSubmit = Edits.Enter,
        };
        return new LeavableField(field, UseState(false), Edits.Leave)
            .Id(FieldId)
            .DefaultFocus()
            .ControlSize(ControlSize.Small)
            .Theme(theme with { Small = theme.Small with { Height = Height, FontSize = 13f, Padding = 6f } });
    }
}
