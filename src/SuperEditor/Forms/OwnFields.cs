using System.Text.Json;
using Super.Ui;
using SuperEditor.Fields;
using SuperEditor.Files;
using SuperEditor.Records;

namespace SuperEditor.Forms;

/// <summary>The field editors that every project has. They're given as a project's own are, and come after those.</summary>
/// <param name="all">Every editor there is, for a field that has others in it.</param>
internal sealed class OwnFields(FieldEditors all) : IFieldPlugin
{
    public IReadOnlyList<IFieldEditor> Editors { get; } =
    [
        new ChoiceFields(),
        new ToggleFields(),
        new FormFieldEditor(schema => schema.IsOnly("integer", "number"), (field, edits, look) => new NumberEditor(field, edits, look.InCell) { Waits = look.Waits }),
        new FormFieldEditor(schema => schema.NamesSomething, (field, edits, _) => new NameEditor(field, edits))
        {
            Below = (field, edits, look) => edits.Referred(field) is { } record ? new ReferredForm(edits, field, record, look) : null,
        },
        new FormFieldEditor(schema => schema.IsOnly("string"), (field, edits, look) => Text(field, edits, live: !look.Waits)),
        new FormFieldEditor(schema => schema.IsVector, VectorEditor.Beside) { Below = VectorEditor.Under, IsOneValue = false },
        new FormFieldEditor(schema => ListEditor.Edits(schema, all), ListEditor.Beside) { Below = ListEditor.Under, IsOneValue = false },
        new FormFieldEditor(schema => DictionaryEditor.Edits(schema, all), DictionaryEditor.Beside) { Below = DictionaryEditor.Under, IsOneValue = false },

        // An object with fields of its own, which are a form inside the form.
        new FormFieldEditor(schema => schema.IsOnly("object") && schema.Names.Count > 0, (field, edits, _) => OverParts(field, edits, field.Value is { ValueKind: JsonValueKind.Object }))
        {
            Below = (field, edits, look) => field.Value is { ValueKind: JsonValueKind.Object } values ? new FieldForm(edits, field.Schema, values, look, field) : null,
            IsOneValue = false,
        },
    ];

    /// <summary>Text to type.</summary>
    /// <param name="live">Whether the value changes with every letter. A running game waits for the whole of it, as it may name something.</param>
    public static UiView Text(FormField field, FieldEdits edits, bool live = false) => new FieldText(
        field,
        edits,
        field.IsNull ? "" : JsonValues.TextOf(field.Value) ?? JsonValues.OneLine(field.Value!.Value),
        ReadText)
    {
        Live = live && !edits.Subject.TakesEachStep,
    };

    /// <summary>
    /// What's beside the label of a field whose parts are under it, which is nothing. One that isn't there can be
    /// added, and a value with other parts than the field has shows as the file has it.
    /// </summary>
    public static UiView OverParts(FormField field, FieldEdits edits, bool fits) =>
        field.IsNull ? AddButton.For(field, edits)
        : fits ? new Spacer()
        : FieldLook.Value(field.Value);

    /// <summary>What a typed text is in JSON. An empty one is null in a field that can be that.</summary>
    private static TypedValue ReadText(FormField field, string text) => new(text.Length == 0 && field.Schema.AllowsNull ? "null" : JsonValues.Text(text));
}

/// <summary>Picks a value from the ones there are, such as an enum's.</summary>
internal sealed class ChoiceFields : IFieldEditor
{
    public bool Edits(IFieldSchema schema) => ChoiceEditor.Choices(schema).Count > 0 || (schema.IsOnly("boolean") && schema.AllowsNull);

    public UiView Beside(IField field) => new ChoiceEditor(field);
}

/// <summary>Turns a yes or no on or off.</summary>
internal sealed class ToggleFields : IFieldEditor
{
    public bool Edits(IFieldSchema schema) => schema.IsOnly("boolean");

    public UiView Beside(IField field)
    {
        var toggle = new Toggle("", field.Value is { ValueKind: JsonValueKind.True }, on => field.Set(on ? "true" : "false")).Id(field.Id);
        return field.Mixed ? new HStack(VerticalAlignment.Center, 6f) { toggle, FieldLook.Line(FieldLook.Differs) } : toggle;
    }
}

/// <summary>
/// An editor for a field that's typed in or that has others in it, which takes more of the form than <see cref="IField"/>
/// has: what's being typed, what's folded, and the other records. The form asks it as it does any other, and as both are
/// parts of this program it knows that the field it's given is an <see cref="EditedField"/>.
/// </summary>
/// <param name="Takes">Which fields it edits.</param>
/// <param name="Control">The control beside the label. It sends what a person does with it to the edits.</param>
internal sealed record FormFieldEditor(Func<FieldSchema, bool> Takes, Func<FormField, FieldEdits, FormLook, UiView> Control) : IFieldEditor
{
    /// <summary>What goes under the label, or null for nothing.</summary>
    public Func<FormField, FieldEdits, FormLook, UiView?> Below { get; init; } = (_, _, _) => null;

    public bool IsOneValue { get; init; } = true;

    public bool Edits(IFieldSchema schema) => Takes((FieldSchema)schema);

    public UiView Beside(IField field) => InForm(field, Control);

    public UiView? Under(IField field) => InForm(field, Below);

    private static T InForm<T>(IField field, Func<FormField, FieldEdits, FormLook, T> make)
    {
        var (shown, edits, look) = (EditedField)field;
        return make(shown, edits, look);
    }
}
