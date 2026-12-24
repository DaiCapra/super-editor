using Super.Ui;
using SuperEditor.Properties;

namespace SuperEditor.Forms;

/// <summary>
/// The record that a field names, as a form under that field. An edit changes that record's own file, so over it is
/// which file that is and how many records use it.
/// </summary>
internal sealed record ReferredForm(FieldEdits Edits, FormField Field, ReferredRecord Referred, FormLook Look) : UiView
{
    /// <summary>The id of the line that says what's edited.</summary>
    public static string NoteId(string path) => "referred:" + path;

    /// <summary>What the paths of the record's fields start with. The id is in it, so what's typed for one record is never another's.</summary>
    public static string PrefixOf(string path, string id) => $"{path}>{id}>";

    protected override UiView Build()
    {
        int users = Edits.Users(Referred);
        string used = users == 1 ? "1 record uses it." : $"{users} records use it.";
        return new VStack(HorizontalAlignment.Leading, 6f)
        {
            PropertiesPanel.Note($"This edits {Referred.Record.File}. {used}").LineLimit(3).Id(NoteId(Field.Path)),
            new FieldForm(Edits, Referred.Schema, Referred.Values, Look, Of: new FieldTarget(Referred.Record, PrefixOf(Field.Path, Referred.Record.Id))),
        }
        .Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)
        .Padding(8f)
        .Border(1f, Environment.Theme.Colors.Border)
        .CornerRadius(Environment.Theme.RadiusSmall)
        .Id(Referred.Record.File);
    }
}
