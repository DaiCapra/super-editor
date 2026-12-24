using Super.Ui;

namespace SuperEditor.Forms;

/// <summary>The fields that the schema puts under one heading. A click on that folds them away and opens them again.</summary>
/// <param name="Part">What the group is to <see cref="FormFolds"/>.</param>
/// <param name="Paths">The paths of its fields, for what's wrong with one that's folded away.</param>
/// <param name="Missing">Whether one of them has to be set and isn't.</param>
internal sealed record FieldGroup(FieldEdits Edits, string Name, string Part, IReadOnlyList<UiView> Rows, IReadOnlyList<string> Paths, bool Missing) : UiView
{
    /// <summary>The id of the heading of a group.</summary>
    public static string IdOf(string part) => "group:" + part;

    protected override UiView Build()
    {
        bool folded = Use(() => Edits.Folded(Part));
        string? refused = Use(() => Edits.RefusedIn(Paths));
        var colors = Environment.Theme.Colors;
        var form = new VStack(HorizontalAlignment.Leading, 6f)
        {
            new FoldButton(Name, folded, () => Edits.Fold(Part), look => new HStack(VerticalAlignment.Center, 4f)
            {
                FoldButton.Arrow(folded, look, colors),
                new Text(Name).FontSize(12f).Weight(FontWeight.SemiBold).Foreground(colors.Foreground).LineLimit(1),
                folded ? new Text($"{Rows.Count}").FontSize(12f).Foreground(Tone.Muted) : null,
            }
            .Frame(height: FieldLook.Height, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)).Id(IdOf(Part)),
        };
        if (!folded)
        {
            foreach (var row in Rows)
            {
                form.Add(row);
            }
        }
        else if ((refused ?? (Missing ? "Something in here has to be set." : null)) is { } problem)
        {
            form.Add(new Text(problem).FontSize(12f).Foreground(colors.Destructive).Id("refused:" + Part));
        }

        return form;
    }
}

/// <summary>What's clicked to fold a part of the form away.</summary>
internal sealed record FoldButton(string Label, bool Folded, Action OnFold, Func<PressState, UiView> Look) : UiView
{
    private const float ArrowSize = 12f;

    /// <summary>The arrow that says whether it's open.</summary>
    public static UiView Arrow(bool folded, PressState look, ThemeColors colors) => new Icon(folded ? IconName.ChevronRight : IconName.ChevronDown)
        .FontSize(ArrowSize)
        .Foreground(look.Hovered ? colors.Foreground : colors.MutedForeground)
        .Frame(ArrowSize, ArrowSize);

    protected override UiView Build() => new Pressable(Look, OnFold) { Focusable = false }.Semantics(UiRole.Disclosure, Label, isChecked: !Folded);
}
