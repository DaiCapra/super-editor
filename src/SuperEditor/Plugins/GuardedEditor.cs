using Super.Ui;
using SuperEditor.Fields;
using SuperEditor.Forms;

namespace SuperEditor.Plugins;

/// <summary>
/// A field editor of a project's own. It's someone else's code, so anything can go wrong in it. A field it throws at is
/// no longer its own: the next editor that takes the field has it, which is one of the editor's own when there's one for
/// it. It keeps the fields it does well. What goes wrong later, when a view it gave is described, is caught the same
/// way where Super can guard a view, which is from 4.5 on. What a click in such a view throws isn't caught.
/// </summary>
/// <param name="all">Every editor there is, which counts the failures so that what shows is built again.</param>
/// <param name="failed">Told of the editor and what went wrong the first time it throws, and not after that.</param>
internal sealed class GuardedEditor(IFieldEditor editor, FieldEditors all, Action<IFieldEditor, string> failed) : IFieldEditor
{
    /// <summary>The fields it threw at, by their schemas. One that's read again is another, and gets another try.</summary>
    private readonly HashSet<IFieldSchema> _failedAt = new(ReferenceEqualityComparer.Instance);

    /// <summary>It's asked once, as the project opens, where a plugin that throws isn't used at all.</summary>
    public bool IsOneValue { get; } = editor.IsOneValue;

    public bool Edits(IFieldSchema schema) => !_failedAt.Contains(schema) && Try(schema, nameof(Edits), () => editor.Edits(schema));

    /// <summary>The control, or the value alone when there's none. That's only until the field's next editor has it, in the next frame.</summary>
    public UiView Beside(IField field) =>
        Try(field.Schema, nameof(Beside), () => Watched(field, nameof(Beside), editor.Beside(field) ?? throw new InvalidOperationException("It gave no control.")))
        ?? FieldLook.Value(field.Value);

    public UiView? Under(IField field) => Try(field.Schema, nameof(Under), () => editor.Under(field) is { } view ? Watched(field, nameof(Under), view) : null);

    /// <summary>A view the editor gave, with the field's value in its place for as long as it can't be described.</summary>
    private UiView Watched(IField field, string what, UiView view)
    {
#if SUPER_SOURCE
        return new Guarded(view, thrown =>
        {
            Failed(field.Schema, $"the view its {what} gave", thrown);
            return FieldLook.Value(field.Value);
        });
#else
        return view;
#endif
    }

    /// <summary>What the editor gives, or nothing when it throws.</summary>
    private T? Try<T>(IFieldSchema schema, string what, Func<T> ask)
    {
        try
        {
            return ask();
        }
        catch (Exception exception)
        {
            Failed(schema, $"its {what}", exception);
            return default;
        }
    }

    /// <summary>Gives the field up, and says so the first time.</summary>
    private void Failed(IFieldSchema schema, string what, Exception exception)
    {
        if (_failedAt.Add(schema))
        {
            all.Failures++;
            if (_failedAt.Count == 1)
            {
                failed(editor, $"{what} threw: {exception.Message}");
            }
        }
    }
}
