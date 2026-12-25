using Super.Ui;
using SuperEditor.Checking;
using SuperEditor.Forms;
using SuperEditor.Properties;

namespace SuperEditor.Records;

/// <summary>
/// The selected record as a form, along the right of the window where an entity's properties are while the scene shows.
/// It changes nothing itself. Each edit is one command, as <see cref="FieldEdits"/> says.
/// </summary>
/// <param name="Names">The id that's typed in the list, as the keyboard is that's then.</param>
/// <param name="Check">What was found wrong with the records. What's wrong with a field shows beside that, and the rest over the form.</param>
public sealed record RecordPanel(RecordSession Records, FieldEdits Edits, RecordNames Names, ContentCheck Check) : UiView
{
    /// <summary>How many of several records are named over the form.</summary>
    private const int MostNamed = 12;

    protected override UiView Build()
    {
        var open = Use(() => Records.Open);
        Use(() => Records.Group.Count > 1 ? Records.ListRevision : 0);
        var records = Use(() => Records.Group);
        bool naming = Use(() => Names.Renaming is not null);
        return PropertiesPanel.Framed(records.Count > 1 ? Several(new RecordGroup(records)) : One(open, naming), Environment.Theme.Colors);
    }

    /// <summary>Several records as one form, which shows what they have in common and sets a field in them all.</summary>
    private UiView Several(RecordGroup group)
    {
        int count = group.Records.Count;
        string named = string.Join(", ", group.Records.Take(MostNamed).Select(record => record.Id)) + (count > MostNamed ? ", …" : "");
        return Content($"{count} records", named, 3, Records.Common(group) is { } common && Records.CatalogSchema is { } schema
            ? new FieldForm(Edits, schema, common.Values, FormLook.Wide)
            : Problem(Records.CatalogProblem ?? "These records can't be read.")).Id(group);
    }

    private UiView One(OpenRecord? open, bool naming)
    {
        if (open is null)
        {
            return PropertiesPanel.Nothing().Id("record-note");
        }

        // Another record's fields are other fields, with nothing left in them of what was typed for this one.
        return Content(open.Record.Id, open.Record.File, 2, open is { Problem: null, Schema: { } schema }
            ? new VStack(HorizontalAlignment.Leading, 6f) { new RecordProblems(Check, open.Record.File, schema), new FieldForm(Edits, schema, open.Values, FormLook.Wide) }
            : Problem(open.Problem ?? "")).Id((open.Record.File, naming));
    }

    private UiView Problem(string text) => new Text(text).FontSize(12f).Foreground(Environment.Theme.Colors.Warning).Id("record-problem");

    /// <summary>The form with what it's of over it.</summary>
    /// <param name="lines">How many lines the note can have.</param>
    private static UiView Content(string title, string note, int lines, UiView form) => new ScrollView
    {
        new VStack(HorizontalAlignment.Leading, 0f)
        {
            PropertiesPanel.Part(new VStack(HorizontalAlignment.Leading, 3f)
            {
                new Text(title).FontSize(15f).Weight(FontWeight.SemiBold).LineLimit(2).Id("record-id"),
                EditorLook.Note(note).LineLimit(lines).Id("record-file"),
            }),
            new Divider(),
            PropertiesPanel.Part(form),
        },
    }
    .Stretched();
}
