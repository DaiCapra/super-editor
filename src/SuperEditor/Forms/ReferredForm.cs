using Super.Ui;

namespace SuperEditor.Forms;

/// <summary>
/// The record that a field names, as a form under that field. An edit changes that record's own file, so over it is
/// which file that is and how many records use it.
/// </summary>
internal sealed record ReferredForm(FieldEdits Edits, FormField Field, ReferredRecord Referred, FormLook Look) : UiView
{
    protected override UiView Build()
    {
        int users = Edits.Subject.Users(Referred);
        string used = users == 1 ? "1 record uses it." : $"{users} records use it.";

        // The id is in the paths of the record's fields, so what's typed for one record is never another's.
        var target = new FieldTarget(Referred.Record, $"{Field.Path}>{Referred.Record.Id}>");
        return new VStack(HorizontalAlignment.Leading, 6f)
        {
            EditorLook.Note($"This edits {Referred.Record.File}. {used}").LineLimit(3).Id("referred:" + Field.Path),
            new FieldForm(Edits, Referred.Schema, Referred.Values, Look, Of: target),
        }
        .Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)
        .Padding(8f)
        .Border(1f, Environment.Theme.Colors.Border)
        .CornerRadius(Environment.Theme.RadiusSmall)
        .Id(Referred.Record.File);
    }
}
