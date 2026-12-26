using System.Text.Json;
using Super;
using Super.Ui;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Scenes;

namespace SuperEditor.Properties;

/// <summary>
/// One component of an entity: its name, which folds it away, and a form of its fields. It's folded in every entity that
/// has one, not in this one alone.
/// </summary>
/// <param name="Field">The component, whose value is the object of its fields.</param>
/// <param name="From">Says which scene it's from when the entity's own file writes nothing for it, or null.</param>
internal sealed record ComponentForm(FieldEdits Edits, FormField Field, string? From) : UiView
{
    /// <summary>What the button says that takes out what's written over a component of a placed scene.</summary>
    public const string PutBack = "Put back what the placed scene has";

    /// <summary>What a component has in it when its file writes nothing for it.</summary>
    public static JsonElement Unwritten { get; } = JsonFiles.Parse("{}");

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        var values = Field.Set ?? Unwritten;
        var fields = Field.Schema;
        bool hasFields = fields.Names.Count > 0 || values.GetPropertyCount() > 0;
        bool folded = Use(() => Edits.Folded(Field.Path)) && hasFields;
        string? refused = Use(() => Edits.Refused(Field.Path, inside: folded));
        string? missing = folded && fields.Names.Any(name => fields.Requires(name) && !values.TryGetProperty(name, out _)) ? "Something in here has to be set." : null;
        return new VStack(HorizontalAlignment.Leading, 8f)
        {
            new HStack(VerticalAlignment.Center, 6f)
            {
                (hasFields
                    ? new FoldButton(Field.Label, folded, () => Edits.Fold(Field.Path), look => new HStack(VerticalAlignment.Center, 4f)
                    {
                        EditorLook.Title(Field.Label).LineLimit(1),
                        FoldButton.Arrow(folded, look, colors),
                    }).Id(FoldButton.IdOf(Field))
                    : EditorLook.Title(Field.Label).LineLimit(1)).Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
                From is null ? null : FieldLook.Line(From).LayoutPriority(1f),
                Field.Set is null ? null : new RemoveComponent(Edits, Field.Path, fields.IsOver ? PutBack : "Remove"),
            },
            folded || !hasFields ? null : new FieldForm(Edits, fields, values, FormLook.Wide, Field),
            FieldLook.Refused(refused ?? missing, Field.Path, colors),
        };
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

/// <summary>A button that gives the entity a component, picked from the ones the game has. It starts with the least it has to have.</summary>
internal sealed record AddComponent(FieldEdits Edits, ComponentSubject Components, SceneEntity Entity) : UiView
{
    protected override UiView Build()
    {
        var picking = UseState(false);
        var button = new Button("Add component", () => picking.Value = true) { Style = ButtonStyle.Secondary };
        return button.ControlSize(ControlSize.Small)
            .Id("add-component")
            .Popover(picking.Value, () => picking.Value = false, new NamePicker(
                () => Components.Addable(Entity),
                "It has every component there is.",
                picking,
                name => Edits.Set(Components.Field(Entity, name)!, Components.Start(name))));
    }
}
