using Super.Ui;
using SuperEditor.Forms;
using SuperEditor.Properties;

namespace SuperEditor.Records;

/// <summary>
/// The selected record as a form, along the right of the window where an entity's properties are while the scene shows.
/// It changes nothing itself. Each edit is one command, as <see cref="FieldEdits"/> says.
/// </summary>
public sealed record RecordPanel(RecordSession Records, FieldEdits Edits) : UiView
{
    protected override UiView Build()
    {
        Use(() => Records.Revision);
        return PropertiesPanel.Framed(Content(), Environment.Theme.Colors);
    }

    private UiView Content()
    {
        if (Records.Open is not { } open)
        {
            return PropertiesPanel.Note("Nothing is selected.").Padding(PropertiesPanel.Inset).Id("record-note");
        }

        var content = new VStack(HorizontalAlignment.Leading, 0f)
        {
            PropertiesPanel.Part(new VStack(HorizontalAlignment.Leading, 3f)
            {
                new Text(open.Record.Id).FontSize(15f).Weight(FontWeight.SemiBold).LineLimit(2).Id("record-id"),
                PropertiesPanel.Note(open.Record.File).LineLimit(2).Id("record-file"),
            }),
            new Divider(),
        };
        content.Add(PropertiesPanel.Part(open is { Problem: null, Schema: { } schema }
            ? new FieldForm(Edits, schema, open.Values, FormLook.Wide)
            : new Text(open.Problem ?? "").FontSize(12f).Foreground(Environment.Theme.Colors.Warning).Id("record-problem")));

        // Another record's fields are other fields, with nothing left in them of what was typed for this one.
        return new ScrollView { content }
            .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
            .Id(open.Record.File);
    }
}
