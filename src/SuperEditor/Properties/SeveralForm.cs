using System.Globalization;
using System.Text.Json;
using Super;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Scenes;
using SuperEditor.SceneView;

namespace SuperEditor.Properties;

/// <summary>
/// The properties of several selected entities as one: how many there are, and a form for each component that they all have.
/// A field reads "Mixed" where they differ, and an edit sets it in all of them.
/// </summary>
internal sealed record SeveralForm(SceneSession Session, SelectionSubject Subject, FieldEdits Edits, SelectedEntities Several) : UiView
{
    protected override UiView Build()
    {
        Use(() => Subject.Revision);
        bool wrong = Use(() => Subject.Others.Count > 0);
        var entities = Subject.In(Several);
        var having = Subject.Having(Several);
        string[] all = [.. having.Where(one => one.InAll && one.Name != SceneTransform.Component).Select(one => one.Name)];
        string[] some = [.. having.Where(one => !one.InAll).Select(one => one.Name)];
        var fields = all.Select(name => (Name: name, Field: Subject.Field(Several, name))).ToList();
        UiView[] unknown = [.. fields.Where(one => one.Field is null).Select(one => Unknown(one.Name, entities))];
        return PropertiesPanel.Parts(
            $"{Several.Paths.Count} entities",
            "entity-name",
            [
                EditorLook.Note(Wording.Listed(Several.Paths)).LineLimit(3).Id("entity-paths"),
                EntityProblems.In(Subject, Edits, wrong),
                some.Length == 0 ? null : EditorLook.Note($"Only some have: {string.Join(", ", some)}.").LineLimit(3).Id("only-some"),
            ],
            [
                Transform(entities, some),
                .. fields.Where(one => one.Field is not null).Select(one => Form(one.Field!, entities).Id("component:" + one.Name)),
                unknown.Length == 0 ? null : new VStack(HorizontalAlignment.Leading, 8f) { EditorLook.Title("Other components"), unknown },
                Subject.Components.Problem is { } problem ? EditorLook.Note(problem).Id("components-note") : new PickButton(
                    "Add component",
                    "add-component",
                    () => Subject.Addable(Several),
                    "They all have every component there is.",
                    name => Edits.Set(Subject.Field(Several, name)!, Subject.Components.Start(name))),
            ]);
    }

    private UiView Transform(IReadOnlyList<SceneEntity> entities, string[] some)
    {
        var transform = Subject.Field(Several, SceneTransform.Component)!;
        return Subject.Having(Several).Contains((SceneTransform.Component, true))
            ? Form(transform, entities) with { Folds = false, Rows = new SharedTransform(Subject, Edits, Several, transform) }
            : new MissingTransform(Edits, transform, some.Contains(SceneTransform.Component) ? "Not all of them have a transform." : "They have no transform.");
    }

    private ComponentForm Form(FormField field, IReadOnlyList<SceneEntity> entities)
    {
        // With nothing of it written, it's from the scenes they place or from Super.
        bool added = entities.All(entity => Subject.Added(entity).Any(one => one.Name == field.Path));
        bool given = entities.All(entity => Session.Whole!.Under(entity.Path, field.Path) is not null);
        string[] placed = [.. entities.Select(entity => entity.PlacedScene).OfType<string>().Distinct()];
        string? from = field.Set is not null ? null
            : added ? ComponentForm.Added
            : given && placed is [var one] ? PropertiesPanel.From(one)
            : "Not set in this scene";
        return new ComponentForm(Edits, field, from) { Source = given && placed is [var source] ? source : null, IsQuiet = added };
    }

    /// <summary>A component that has no fields here: its value when they all have the same one.</summary>
    private UiView Unknown(string name, IReadOnlyList<SceneEntity> entities)
    {
        var values = entities.Select(entity => entity.Components.TryGetValue(name, out var written) ? written : Session.Whole!.Under(entity.Path, name)).ToList();
        bool same = values.All(value => JsonValues.Same(value?.GetRawText(), values[0]?.GetRawText()));
        return PropertiesPanel.Row(name, new HStack(VerticalAlignment.Center, 6f)
        {
            FieldLook.Line(same && values[0] is { } value ? JsonValues.OneLine(value) : FieldLook.Differs).Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
            entities.Any(entity => entity.Has(name)) ? new RemoveComponent(Edits, name, "Remove") : null,
        }).Id("component:" + name);
    }
}

/// <summary>
/// The rows of the transforms of several entities. Each number is a field of its own, as the entities can have the same
/// height and stand in different places. The form of one entity has its vectors as a whole.
/// </summary>
internal sealed record SharedTransform(SelectionSubject Subject, FieldEdits Edits, SelectedEntities Several, FormField Transform) : UiView
{
    private const float AxisWidth = 9f;
    private static readonly FormLook Look = FormLook.Narrow;

    protected override UiView Build()
    {
        // A vector is mixed as long as one of its numbers is, so the transform alone doesn't tell that another one changed.
        Use(() => Subject.Revision);
        return new VStack(HorizontalAlignment.Leading, 6f) { SceneTransform.Order.Select(Row) };
    }

    private UiView Row(string name)
    {
        var colors = Environment.Theme.Colors;
        var schema = Transform.Schema.Field(name)!;
        string path = $"{Transform.Path}.{name}";
        var (_, refused, _) = Use(() => Edits.Problem(path, inside: true));

        bool isSet = Subject.IsWritten(Several, path);
        var vector = new FormField(path, FieldForm.LabelOf(name, schema), schema, Transform.Set is { } set && set.TryGetProperty(name, out var value) ? value : null, Required: false);
        var numbers = new Grid(schema.MinItems, 6f);
        for (int axis = 0; axis < schema.MinItems; axis++)
        {
            var number = Subject.Number(vector, axis);
            var ink = AxisColors.Of(axis);
            numbers.Add(new HStack(VerticalAlignment.Center, 3f)
            {
                new Text(number.Label[^1..]).FontSize(11f).Weight(FontWeight.SemiBold).Foreground(ink).Frame(width: AxisWidth, height: FieldLook.Height)
                    .Draggable(start => start.Button == MouseButton.Left ? Edits.Grab(number, Read) : null)
                    .Id(VectorEditor.DragId(number.Path)),
                new FieldText(number, Edits, number.Set?.GetRawText() ?? "", Read) { Live = true },
            });
        }

        return new VStack(HorizontalAlignment.Leading, 4f)
        {
            new HStack(VerticalAlignment.Center, 6f)
            {
                FieldLook.Explained(FieldLook.Line(vector.Label).Frame(width: Look.LabelWidth, alignment: Alignment.Leading), vector, colors),
                numbers.Opacity(isSet ? 1f : FieldRow.Quiet).Frame(maxWidth: UiExtensions.Infinity),
                new ClearButton(Edits, vector, isSet),
            }
            .Frame(minHeight: FieldLook.Height, maxWidth: UiExtensions.Infinity),
            FieldLook.Refused(refused, path, colors),
        }
        .Id(FieldLook.RowId(path));
    }

    /// <summary>A number the game can read, which keeps these as floats.</summary>
    private static TypedValue Read(FormField field, string text)
    {
        var typed = NumberEditor.Read(field, text);
        return typed.Json is { } json && !float.IsFinite(float.Parse(json, NumberStyles.Float, CultureInfo.InvariantCulture))
            ? new TypedValue(null, $"{text.Trim()} is too big a number.")
            : typed;
    }
}
