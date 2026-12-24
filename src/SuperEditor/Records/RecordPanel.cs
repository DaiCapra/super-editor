using Super.Ui;
using SuperEditor.Forms;
using SuperEditor.Properties;

namespace SuperEditor.Records;

/// <summary>
/// The selected record as a form, along the right of the window where an entity's properties are while the scene shows.
/// It changes nothing itself. Each edit is one command, as <see cref="FieldEdits"/> says.
/// </summary>
/// <param name="Names">The id that's typed in the list, as the keyboard is that's then.</param>
public sealed record RecordPanel(RecordSession Records, FieldEdits Edits, RecordNames Names) : UiView
{
    /// <summary>How many of several records are named over the form.</summary>
    private const int MostNamed = 12;

    protected override UiView Build()
    {
        Use(() => Records.Revision);
        Use(() => Records.Group.Count > 1 ? Records.ListRevision : 0);
        var group = Use(() => Records.Group);
        bool naming = Use(() => Names.Renaming is not null);
        return PropertiesPanel.Framed(group.Count > 1 ? Several(new RecordGroup(group)) : Content(naming), Environment.Theme.Colors);
    }

    /// <summary>Several records as one form, which shows what they have in common and sets a field in them all.</summary>
    private UiView Several(RecordGroup group)
    {
        var content = new VStack(HorizontalAlignment.Leading, 0f)
        {
            PropertiesPanel.Part(new VStack(HorizontalAlignment.Leading, 3f)
            {
                new Text($"{group.Records.Count} records").FontSize(15f).Weight(FontWeight.SemiBold).Id("record-id"),
                PropertiesPanel.Note(string.Join(", ", group.Records.Take(MostNamed).Select(record => record.Id)) + (group.Records.Count > MostNamed ? ", …" : "")).LineLimit(3).Id("record-file"),
            }),
            new Divider(),
        };
        content.Add(PropertiesPanel.Part(Records.Common(group) is { } common && Records.CatalogSchema is { } schema
            ? new FieldForm(Edits, schema, common.Values, FormLook.Wide)
            : new Text(Records.CatalogProblem ?? "These records can't be read.").FontSize(12f).Foreground(Environment.Theme.Colors.Warning).Id("record-problem")));
        return new ScrollView { content }
            .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
            .Id(group);
    }

    private UiView Content(bool naming)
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
            .Id((open.Record.File, naming));
    }
}
