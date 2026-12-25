using Super.Ui;

namespace SuperEditor.Fields;

/// <summary>
/// What one kind of field is edited with, in a form or in a cell of a table. The editor's own implement this as a
/// project's do.
/// </summary>
public interface IFieldEditor
{
    /// <summary>
    /// Whether it edits fields like this one. The first editor that says yes gets the field, and has to show every value
    /// it can have: null when it allows that, and whatever else someone wrote in the file.
    /// </summary>
    bool Edits(IFieldSchema schema);

    /// <summary>The control for a field, beside its label.</summary>
    UiView Beside(IField field);

    /// <summary>What goes under the label, as wide as the form, or null for a field that's all on one line.</summary>
    UiView? Under(IField field) => null;

    /// <summary>
    /// Whether the value is one on a line of its own. The control then has to show that several records differ, as
    /// <see cref="IField.Mixed"/> says, and it's used in the cells of tables too.
    /// </summary>
    bool IsOneValue => true;
}
