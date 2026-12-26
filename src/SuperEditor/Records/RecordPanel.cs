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
    public const string OpenId = "record-open";

    /// <summary>Shows the record in the Records tab, for a form that's beside something else. Without it there's no button for that.</summary>
    public Action<RecordFile>? OnOpen { get; init; }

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
        var show = OnOpen is null
            ? null
            : new Button("Show in Records", () => OnOpen(open.Record)) { Style = ButtonStyle.Secondary }.ControlSize(ControlSize.Small).Id(OpenId);
        return Content(open.Record.Id, open.Record.File, 2, open is { Problem: null, Schema: { } schema }
            ? new VStack(HorizontalAlignment.Leading, 6f) { new RecordProblems(Check, Edits, open.Record.File, schema), new FieldForm(Edits, schema, open.Values, FormLook.Wide) }
            : Problem(open.Problem ?? ""), show).Id((open.Record.File, naming));
    }

    private UiView Problem(string text) => new Text(text).FontSize(12f).Foreground(Environment.Theme.Colors.Warning).Id("record-problem");

    /// <summary>The form with what it's of over it.</summary>
    /// <param name="lines">How many lines the note can have.</param>
    /// <param name="show">A button under the note, or null for none.</param>
    private static UiView Content(string title, string note, int lines, UiView form, UiView? show = null) =>
        PropertiesPanel.Parts(title, "record-id", [EditorLook.Note(note).LineLimit(lines).Id("record-file"), show?.Margin(0f, 5f, 0f, 0f)], form);
}
