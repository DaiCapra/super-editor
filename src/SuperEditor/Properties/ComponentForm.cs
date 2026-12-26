using System.Text.Json;
using Super;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Records;

namespace SuperEditor.Properties;

/// <summary>
/// One component of an entity, or of several: its name, which folds it away, and a form of its fields. It's folded in every
/// entity that has one, not in this one alone.
/// </summary>
/// <param name="Field">The component, whose value is the object of its fields.</param>
/// <param name="From">Says where it's from when the entity's own file writes nothing for it, such as the scene, or null.</param>
internal sealed record ComponentForm(FieldEdits Edits, FormField Field, string? From) : UiView
{
    /// <summary>What the button says that takes out what's written over a component of a placed scene.</summary>
    public const string PutBack = "Put back what the placed scene has";

    /// <summary>What a component reads that Super adds by itself.</summary>
    public const string Added = "Added automatically";

    private const float TipWidth = 260f;

    /// <summary>What a component has in it when its file writes nothing for it.</summary>
    public static JsonElement Unwritten { get; } = JsonFiles.Parse("{}");

    /// <summary>The scene that has the component too, which the values that aren't written here come from, or null when none has.</summary>
    public string? Source { get; init; }

    /// <summary>What moves the component's values here into <see cref="Source"/>, or null when nothing can.</summary>
    public ApplyToSource? Apply { get; init; }

    /// <summary>More about <see cref="From"/>, for its tooltip, or null when it says it all.</summary>
    public string? About { get; init; }

    /// <summary>Whether it's there without anyone having asked for it, and so is quieter than the others.</summary>
    public bool IsQuiet { get; init; }

    /// <summary>Whether a click on the name folds it away.</summary>
    public bool Folds { get; init; } = true;

    public FormLook Look { get; init; } = FormLook.Wide;

    /// <summary>What's in place of the form of its fields, or null for that.</summary>
    public UiView? Rows { get; init; }

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        var values = Field.Set ?? Unwritten;
        var fields = Field.Schema;
        bool hasFields = fields.Names.Count > 0 || values.GetPropertyCount() > 0;
        bool folded = Use(() => Edits.Folded(Field.Path)) && hasFields && Folds;
        var (_, refused, fix) = Use(() => Edits.Problem(Field.Path, inside: folded));

        // What the source scene refused stands until another command has run.
        var notApplied = UseState<(string Why, int Revision)?>(null);
        int ran = Use(() => Apply?.Commands.Revision ?? 0);
        string? why = notApplied.Value is { } last && last.Revision == ran ? last.Why : null;
        string? missing = folded && fields.Names.Any(name => fields.Requires(name) && !values.TryGetProperty(name, out _)) ? "Something in here has to be set." : null;
        var title = EditorLook.Title(Field.Label).LineLimit(1).Opacity(IsQuiet ? FieldRow.Quiet : 1f);
        var from = From is null ? null : FieldLook.Line(From);
        return new VStack(HorizontalAlignment.Leading, 8f)
        {
            new HStack(VerticalAlignment.Center, 6f)
            {
                (hasFields && Folds
                    ? new FoldButton(Field.Label, folded, () => Edits.Fold(Field.Path), look => new HStack(VerticalAlignment.Center, 4f)
                    {
                        title,
                        FoldButton.Arrow(folded, look, colors),
                    }).Id(FoldButton.IdOf(Field))
                    : title).Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
                (About is null ? from : from?.Tooltip(EditorLook.Tip(About, colors, TipWidth)))?.LayoutPriority(1f),
                Field.Set is null || Apply is null || Source is null ? null : new ApplyComponent(Edits, Apply, Field.Path, Source, notApplied),
                Field.Set is null ? null : new RemoveComponent(Edits, Field.Path, Source is null ? "Remove" : PutBack),
            },
            folded || !hasFields ? null : (Rows ?? new FieldForm(Edits, fields, values, Look, Field)).Id("fields:" + Field.Path),
            Field.Set is null || Source is null || folded || !hasFields ? null : EditorLook.Note(SetHere(fields, values, Source)).LineLimit(3).Id("source:" + Field.Path),
            FieldLook.Fixable(FieldLook.Refused(refused ?? why ?? missing, Field.Path, colors), "fix:" + Field.Path, refused is null ? null : fix, Edits),
        };
    }

    /// <summary>Which values of a component are written over the ones of the scene it's from, and that the rest are that scene's.</summary>
    private static string SetHere(FieldSchema fields, JsonElement values, string source)
    {
        string[] here = [.. values.EnumerateObject().Select(value => value.Name).Distinct().Select(name => fields.Field(name) is { } field ? FieldForm.LabelOf(name, field) : name)];
        return here.Length == 0 ? $"Nothing is set here. All of it is from {source}." : $"Set here: {string.Join(", ", here)}. The rest is from {source}.";
    }
}

/// <summary>What moves a component that's written over a placed scene's into that scene.</summary>
/// <param name="Entity">The entity that places the scene.</param>
internal sealed record ApplyToSource(ICommandRunner Commands, string Scene, string Entity)
{
    /// <summary>The command that does it for a component, which can be one inside, such as <c>flame/pointLight</c>.</summary>
    public string Command(string component) =>
        $"scene apply {CommandArguments.Written(Scene)} {CommandArguments.Written(Entity)} {CommandArguments.Written(component)}";
}

/// <summary>The button that moves what's written over a component into the scene it's from.</summary>
/// <param name="Refused">Takes why it couldn't, and how many commands had run by then.</param>
internal sealed record ApplyComponent(FieldEdits Edits, ApplyToSource Apply, string Component, string Source, State<(string Why, int Revision)?> Refused) : UiView
{
    private const float Size = 16f;
    private const float TipWidth = 240f;

    public static string IdOf(string component) => "apply-component:" + component;

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        return EditorLook.IconButton(IconName.ArrowUp, 10f, Size, Size, $"Apply {Component} to {Source}", colors, Run)
            .Tooltip(EditorLook.Tip($"Apply to {Source}. This changes that scene itself, and so everywhere it's placed.", colors, TipWidth))
            .Id(IdOf(Component));
    }

    private void Run()
    {
        // What's being typed goes along with the rest.
        Edits.Settle();
        var result = Apply.Commands.Run(Apply.Command(Component));
        Refused.Value = result.Ok ? null : (result.Text, Apply.Commands.Revision);
    }
}

/// <summary>The button that takes a component out of the entity's file.</summary>
/// <param name="Tip">What that does. For one that's written over a placed scene's, it brings that one back.</param>
internal sealed record RemoveComponent(FieldEdits Edits, string Component, string Tip) : UiView
{
    private const float Size = 16f;

    public static string IdOf(string component) => "remove-component:" + component;

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        return EditorLook.IconButton(IconName.Close, 10f, Size, Size, $"{Tip} {Component}", colors, () => Edits.Remove(Component))
            .Tooltip(EditorLook.Tip(Tip, colors))
            .Id(IdOf(Component));
    }
}

/// <summary>A button that opens a list of names to pick one from, such as the components to add.</summary>
/// <param name="Find">Every name there is to pick, looked for as the list opens.</param>
/// <param name="Nothing">What the list says when there's none.</param>
internal sealed record PickButton(string Label, string Key, Func<IReadOnlyList<string>> Find, string Nothing, Action<string> OnPick) : UiView
{
    protected override UiView Build()
    {
        var picking = UseState(false);
        return new Button(Label, () => picking.Value = true) { Style = ButtonStyle.Secondary }
            .ControlSize(ControlSize.Small)
            .Id(Key)
            .Popover(picking.Value, () => picking.Value = false, new NamePicker(Find, Nothing, picking, OnPick));
    }
}
