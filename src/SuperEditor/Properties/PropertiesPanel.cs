using System.Text.Json;
using Super.Ui;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;
using SuperEditor.Scenes;

namespace SuperEditor.Properties;

/// <summary>
/// The properties of the selected entity, along the right of the window: what it's called, and a form for each of its
/// components, those it has from the scene it places too. A component that the game's schema says nothing of shows as the
/// file has it. It changes nothing itself. Each edit is one command, as <see cref="FieldEdits"/> says.
/// </summary>
/// <param name="Edits">The edits of the components.</param>
/// <param name="Names">What's typed in the hierarchy, as the keyboard is that's then.</param>
public sealed record PropertiesPanel(SceneSession Session, ComponentSubject Components, FieldEdits Edits, HierarchyEdits Names) : UiView
{
    /// <summary>The room between the panel's edges and what's in it, the same as before the header's title.</summary>
    internal const float Inset = 12f;

    /// <summary>The room for a component's name, so the values of several start at the same place.</summary>
    private const float NameWidth = 88f;

    protected override UiView Build()
    {
        // The numbers are other numbers after the files are read again.
        Use(() => (Session.Revision, Components.Revision));
        string? selected = Use(() => Session.Selected);
        bool naming = Use(() => Names.Renaming is not null);
        return Framed(Content(selected, naming), Environment.Theme.Colors);
    }

    /// <summary>The panel with its header and this under it, whatever the properties are of.</summary>
    internal static UiView Framed(UiView? content, ThemeColors colors) =>
        EditorLook.Panel(EditorLayout.PropertiesWidth, EditorLook.Title("Properties").AsHeader(), content, colors).Id("properties");

    /// <summary>What stands in the panel while there's nothing to show the properties of.</summary>
    internal static UiView Nothing() => EditorLook.Note("Nothing is selected.").Padding(Inset);

    private UiView? Content(string? selected, bool naming)
    {
        if (Session.Scene is not { } scene)
        {
            return null;
        }

        if (selected is null || scene.Find(selected) is not { } entity)
        {
            return Nothing().Id("properties-note");
        }

        var given = Session.Whole!.Given(entity.Path);
        UiView?[] notes =
        [
            entity.Path == entity.Name ? null : EditorLook.Note(entity.Path).LineLimit(2).Id("entity-path"),
            entity.PlacedScene is { } placed ? EditorLook.Note($"Places the scene {placed}.").LineLimit(2).Id("placed-scene") : null,
            entity.PlacedScene is { } source && !Session.Whole.IsMissing(entity.Path) ? Inside(entity, source).Padding(6f, 0f, 0f, 0f) : null,
        ];

        string[] own = [.. entity.Components.Keys.Where(name => name != SceneTransform.Component)];

        // Null takes what a placed scene has out of it. Anywhere else it's a mistake, and shows as the file has it.
        string[] takenOut = [.. entity.Components.Keys.Where(name => ComponentSubject.IsTakenOut(entity, name))];
        own = [.. own.Except(takenOut)];
        string[] fromPlaced = [.. given.Keys.Where(name => !entity.Has(name) && name != SceneTransform.Component)];
        string from = $"From {entity.PlacedScene}";

        // Another entity's fields are other fields, with nothing left in them of what was typed for this one. They're
        // other ones while a name is typed in the hierarchy too, as only then the keyboard goes from them to that.
        return Parts(
            entity.Name,
            "entity-name",
            notes,
            [
                takenOut.Contains(SceneTransform.Component) ? null : Transform(entity),
                .. Forms(own, null),
                Rows("Other components", "component:", own, entity.Components, "Remove"),
                .. Forms(fromPlaced, from),
                Rows(from, "given:", fromPlaced, given, null),
                Rows($"Taken out of {entity.PlacedScene}", "taken-out:", takenOut, null, "Put back"),
                Components.Problem is { } problem ? EditorLook.Note(problem).Id("components-note") : Add(entity),
            ])
            .Id((entity.Path, naming));

        IEnumerable<UiView> Forms(IEnumerable<string> names, string? placed) => names
            .Select(name => Components.Field(entity, name))
            .OfType<FormField>()
            .Select(field => new ComponentForm(Edits, field, placed).Id((placed is null ? "component:" : "given:") + field.Path));

        // The ones with no fields here have a row each under a title. With none of them there's no title either.
        UiView? Rows(string title, string id, string[] names, IReadOnlyDictionary<string, JsonElement>? values, string? remove)
        {
            UiView[] rows =
            [
                .. names.Where(name => values is null || Components.Field(entity, name) is null).Select(name => Row(
                    name,
                    new HStack(VerticalAlignment.Center, 6f)
                    {
                        (values is null ? new Spacer() : FieldLook.Line(JsonValues.OneLine(values[name]))).Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
                        remove is null ? null : new RemoveComponent(Edits, name, remove),
                    }).Id(id + name)),
            ];
            return rows.Length == 0 ? null : new VStack(HorizontalAlignment.Leading, 8f) { EditorLook.Title(title), rows };
        }
    }

    /// <summary>A button that gives the entity a component, picked from the ones the game has. It starts with the least it has to have.</summary>
    private PickButton Add(SceneEntity entity) => new(
        "Add component",
        "add-component",
        () => Components.Addable(entity),
        "It has every component there is.",
        name => Edits.Set(Components.Field(entity, name)!, Components.Start(name)));

    /// <summary>
    /// What can be done with what's inside the scene the entity places, in this place only. A change starts with nothing in it,
    /// and its form then has what the scene gives as the defaults.
    /// </summary>
    private HStack Inside(SceneEntity entity, string source) => new(VerticalAlignment.Center, 8f)
    {
        new PickButton(
            "Change inside",
            "change-inside",
            () => Components.Changeable(entity),
            $"There's nothing more in {source} to change here.",
            path => Edits.Set(Components.Field(entity, path)!, "{}")),
        new PickButton(
            "Take out",
            "take-out",
            () => Components.Removable(entity),
            $"There's nothing in {source} to take out.",
            path =>
            {
                Edits.Settle();
                Names.TakeOut(entity.Path, path);
            }),
    };

    /// <summary>What the panel has for one thing: its name with notes under it, and then each part with a line over it.</summary>
    internal static UiView Parts(string name, string nameId, UiView?[] notes, params UiView?[] parts) => new ScrollView
    {
        new VStack(HorizontalAlignment.Leading, 0f)
        {
            Part(new VStack(HorizontalAlignment.Leading, 3f) { new Text(name).FontSize(15f).Weight(FontWeight.SemiBold).LineLimit(2).Id(nameId), notes.OfType<UiView>() }),
            parts.OfType<UiView>().SelectMany(part => new[] { new Divider(), Part(part) }),
        },
    }
    .Stretched();

    /// <summary>One part of the panel, as wide as the panel is and with room round it.</summary>
    private static UiView Part(UiView part) => part.Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading).Padding(Inset);

    /// <summary>The transform's rows, or a button that adds one, and under either what a command refused to do.</summary>
    private UiView Transform(SceneEntity entity)
    {
        var transform = Components.Field(entity, SceneTransform.Component)!;
        bool given = Session.Whole!.Given(entity.Path).ContainsKey(SceneTransform.Component);
        var written = transform.Set ?? (given ? ComponentForm.Unwritten : null);
        string? refused = Use(() => Edits.Refused(SceneTransform.Component));
        var add = new Button("Add transform", () => Edits.Set(transform, "{}")) { Style = ButtonStyle.Secondary };
        return new VStack(HorizontalAlignment.Leading, 8f)
        {
            new HStack(VerticalAlignment.Center, 6f)
            {
                EditorLook.Title("Transform").Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
                transform.Set is null ? null : new RemoveComponent(Edits, transform.Path, given ? ComponentForm.PutBack : "Remove"),
            },
            written is { } values ? new FieldForm(Edits, transform.Schema, values, FormLook.Narrow, transform) : EditorLook.Note("This entity has no transform."),
            written is null ? add.ControlSize(ControlSize.Small).Id("add-transform") : null,

            // The rows say what was refused in them.
            FieldLook.Refused(refused, SceneTransform.Component, Environment.Theme.Colors),
        };
    }

    /// <summary>What the panel has no field for, such as a component: its name and its value, on one line.</summary>
    internal static UiView Row(string name, UiView value) => new HStack(VerticalAlignment.Center, 8f)
    {
        new Text(name).FontSize(13f).LineLimit(1).Frame(minWidth: NameWidth, alignment: Alignment.Leading).LayoutPriority(1f),
        value,
    }
    .Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading);
}
