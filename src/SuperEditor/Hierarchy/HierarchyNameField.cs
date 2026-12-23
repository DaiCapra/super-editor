using Super.Ui;
using SuperEditor.Properties;

namespace SuperEditor.Hierarchy;

/// <summary>
/// The field an entity's name is typed in, in its row. It has the keyboard from when it shows. Enter takes the name and
/// so does leaving the field. Escape empties it, so that nothing is left to take, and <see cref="HierarchyKeys"/> ends it.
/// </summary>
/// <param name="Name">The name the entity has, which shows while the field is empty.</param>
internal sealed record HierarchyNameField(HierarchyEdits Edits, string Name) : UiView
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
            .Id(HierarchyPanel.NameId)
            .DefaultFocus()
            .ControlSize(ControlSize.Small)
            .Theme(theme with { Small = theme.Small with { Height = Height, FontSize = 13f, Padding = 6f } });
    }
}
