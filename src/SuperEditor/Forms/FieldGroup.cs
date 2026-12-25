using Super.Ui;

namespace SuperEditor.Forms;

/// <summary>The fields that the schema puts under one heading. A click on that folds them away and opens them again.</summary>
/// <param name="Part">What the group is to <see cref="FormFolds"/>.</param>
/// <param name="Fields">Its fields, each with its row in the form.</param>
internal sealed record FieldGroup(FieldEdits Edits, string Name, string Part, IReadOnlyList<(FormField Field, UiView Row)> Fields) : UiView
{
    protected override UiView Build()
    {
        bool folded = Use(() => Edits.Folded(Part));

        // What's wrong with a field that's folded away is said here.
        string? refused = Use(() => Fields.Select(field => Edits.Refused(field.Field.Path, inside: true)).FirstOrDefault(problem => problem is not null));
        string? missing = Fields.Any(field => field.Field.IsMissing) ? "Something in here has to be set." : null;
        var colors = Environment.Theme.Colors;
        return new VStack(HorizontalAlignment.Leading, 6f)
        {
            new FoldButton(Name, folded, () => Edits.Fold(Part), look => new HStack(VerticalAlignment.Center, 4f)
            {
                FoldButton.Arrow(folded, look, colors),
                new Text(Name).FontSize(12f).Weight(FontWeight.SemiBold).Foreground(colors.Foreground).LineLimit(1),
                folded ? FieldLook.Line($"{Fields.Count}") : null,
            }
            .Frame(height: FieldLook.Height, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)).Id("group:" + Part),
            folded ? FieldLook.Refused(refused ?? missing, Part, colors) : null,
            folded ? [] : Fields.Select(field => field.Row),
        };
    }
}

/// <summary>What's clicked to fold a part of the form away.</summary>
internal sealed record FoldButton(string Label, bool Folded, Action OnFold, Func<PressState, UiView> Look) : UiView
{
    private const float ArrowSize = 12f;

    /// <summary>The arrow that says whether it's open.</summary>
    public static UiView Arrow(bool folded, PressState look, ThemeColors colors) =>
        EditorLook.Icon(folded ? IconName.ChevronRight : IconName.ChevronDown, ArrowSize, look, colors).Frame(ArrowSize, ArrowSize);

    /// <summary>The arrow by itself, for a field that has no label to click.</summary>
    public static UiView Alone(FormField field, bool folded, Action onFold, ThemeColors colors) =>
        new FoldButton(field.Label, folded, onFold, look => Arrow(folded, look, colors)).Id(IdOf(field));

    public static string IdOf(FormField field) => "fold:" + field.Path;

    protected override UiView Build() => EditorLook.Clickable(Look, OnFold).Semantics(UiRole.Disclosure, Label, isChecked: !Folded);
}
