using System.Text.Json;
using SuperEditor.Fields;

namespace SuperEditor.Forms;

/// <summary>A field of a form as a field editor gets it. A project's sees no more of it than <see cref="IField"/> has.</summary>
internal sealed record EditedField(FormField Field, FieldEdits Edits, FormLook Look) : IField
{
    public IFieldSchema Schema => Field.Schema;

    public string Label => Field.Label;

    public string Id => FieldLook.Id(Field.Path);

    public JsonElement? Value => Field.Value;

    public bool Mixed => Field.Mixed;

    public bool InCell => Look.InCell;

    public void Set(string json) => Edits.Set(Field, json);
}
