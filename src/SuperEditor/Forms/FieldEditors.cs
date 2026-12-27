using SuperEditor.Fields;
using SuperEditor.Plugins;
using SuperEditor.Records;

namespace SuperEditor.Forms;

/// <summary>
/// Every field editor there is for a project: those of its plugins, if it has any, and then the editor's own, which are
/// given as a plugin's are. The first that says it edits a field does. So a project's own have the fields they name, even
/// ones the editor has something for, and the rest are edited as they are in any project.
/// </summary>
public sealed class FieldEditors
{
    private readonly IReadOnlyList<IFieldEditor> _all;

    public FieldEditors(params IEnumerable<IFieldPlugin> plugins) => _all = [.. plugins.Append(new OwnFields(this)).SelectMany(plugin => plugin.Editors)];

    /// <summary>The same for the plugins of a project, whose code is someone else's. A field that one of their editors throws at gets another.</summary>
    /// <param name="failed">Told of an editor and what went wrong the first time that it throws.</param>
    public FieldEditors(IEnumerable<IFieldPlugin> plugins, Action<IFieldEditor, string> failed) =>
        _all = [.. plugins.SelectMany(plugin => plugin.Editors).Select(editor => new GuardedEditor(editor, this, failed)), .. new OwnFields(this).Editors];

    /// <summary>The editor's own, for a project that has none.</summary>
    public static FieldEditors Own { get; } = new();

    /// <summary>
    /// Rises each time an editor of a project's threw at a field, which has another editor or none from then on. A view
    /// that asks for the editor of a field reads this too, so that it asks again.
    /// </summary>
    public int Failures { get; internal set; }

    /// <summary>The editor for a field, or null when there's none and the form can only show it.</summary>
    public IFieldEditor? For(FieldSchema schema) => _all.FirstOrDefault(editor => editor.Edits(schema));
}
