using System.Text.Json;
using Super.Ui;
using SuperEditor.Checking;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Fonts;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;
using SuperEditor.Scenes;

namespace SuperEditor.Properties;

/// <summary>
/// The properties of the selected entity: what it's called, and a form for each of its
/// components, those it has from the scene it places too. A component that the game's schema says nothing of shows as the
/// file has it. It changes nothing itself. Each edit is one command, as <see cref="FieldEdits"/> says.
/// </summary>
/// <param name="Subject">What's selected, as <paramref name="Edits"/> edits it.</param>
/// <param name="Edits">The edits of the components.</param>
/// <param name="Names">What's typed in the hierarchy, as the keyboard is that's then.</param>
/// <param name="Commands">What runs a command that's no edit of a field.</param>
public sealed record PropertiesPanel(SceneSession Session, SelectionSubject Subject, FieldEdits Edits, HierarchyEdits Names, ICommandRunner Commands) : UiView
{
    /// <summary>The room between the panel's edges and what's in it, the same as before the header's title.</summary>
    internal const float Inset = 12f;

    /// <summary>The room for a component's name, so the values of several start at the same place.</summary>
    private const float NameWidth = 88f;

    private ComponentSubject Components => Subject.Components;

    protected override UiView Build()
    {
        // The numbers are other numbers after the files are read again.
        Use(() => (Session.Revision, Components.Revision));
        string? selected = Use(() => Session.Selected);
        bool naming = Use(() => Names.Renaming is not null);
        bool wrong = Use(() => Subject.Others.Count > 0);
        var several = Use(() => Subject.Several);
        return Framed(several is null ? Content(selected, naming, wrong) : new SeveralForm(Session, Subject, Edits, several).Id((several, naming)), Environment.Theme.Colors);
    }

    /// <summary>The panel with this in it, whatever the properties are of.</summary>
    internal static UiView Framed(UiView? content, ThemeColors colors) =>
        EditorLook.Panel(content, colors).Id("properties");

    /// <summary>What stands in the panel while there's nothing to show the properties of.</summary>
    internal static UiView Nothing() => EditorLook.Note("Nothing selected.").Padding(Inset);

    /// <param name="wrong">Whether something is wrong that no field shows.</param>
    private UiView? Content(string? selected, bool naming, bool wrong)
    {
        if (Session.Scene is not { } scene)
        {
            return null;
        }

        if (Session.Selection.Count > 1 && Session.Selection.Any(path => WholeScene.PathInside(path) is not null))
        {
            return EditorLook.Note("Select one thing at a time to see what it is inside a prefab.").Padding(Inset).Id("properties-note");
        }

        if (selected is not null && WholeScene.PathInside(selected) is { } inside
            && scene.Find(WholeScene.OwnerOf(selected)) is { PlacedScene: not null } owner && Session.Whole!.Scene.Find(selected) is { } laid)
        {
            return OfInside(owner, inside, laid, naming);
        }

        if (selected is null || scene.Find(selected) is not { } entity)
        {
            return Nothing().Id("properties-note");
        }

        var given = Session.Whole!.Given(entity.Path);
        UiView?[] notes =
        [
            entity.Path == entity.Name ? null : EditorLook.Note(entity.Path).LineLimit(2).Id("entity-path"),
            entity.PlacedScene is { } placed ? EditorLook.Note(SceneNames.IsPrefab(placed) ? $"Prefab: {SceneNames.Plain(placed)}" : $"Scene: {placed}").LineLimit(2).Id("placed-scene") : null,
            EntityProblems.In(Subject, Edits, wrong),
            entity.PlacedScene is not null && !Session.Whole.IsMissing(entity.Path) ? Inside(entity).Padding(6f, 0f, 0f, 0f) : null,
        ];

        // Null takes what a placed scene has out of it. Anywhere else it's a mistake, and shows as the file has it.
        string[] takenOut = [.. entity.Components.Keys.Where(name => ComponentSubject.IsTakenOut(entity, name))];
        string[] own = [.. entity.Components.Keys.Where(name => name != SceneTransform.Component && !takenOut.Contains(name))];
        string[] fromPlaced = [.. given.Keys.Where(name => !entity.Has(name) && name != SceneTransform.Component)];
        string from = From(entity.PlacedScene);
        var added = Subject.Added(entity);

        // Another entity's fields are other fields, with nothing left in them of what was typed for this one. They're
        // other ones while a name is typed in the hierarchy too, as only then the keyboard goes from them to that.
        return Parts(
            entity.Name,
            "entity-name",
            notes,
            [
                takenOut.Contains(SceneTransform.Component) ? null : Transform(entity, added.FirstOrDefault(one => one.Name == SceneTransform.Component)),
                Placed(entity),
                .. Forms(own, null),
                Rows("Other components", "component:", own, entity.Components, "Remove"),
                .. Forms(fromPlaced, from),
                Rows(from, "given:", fromPlaced, given, null),
                .. added.Where(one => one.Name != SceneTransform.Component).Select(AddedForm).OfType<UiView>(),
                Rows($"Taken out of {Named(entity.PlacedScene)}", "taken-out:", takenOut, null, "Put back"),
                Components.Problem is { } problem ? EditorLook.Note(problem).Id("components-note") : Add(entity),
            ])
            .Id((entity.Path, naming));

        IEnumerable<UiView> Forms(IEnumerable<string> names, string? placed) => names
            .Select(name => Subject.Field(entity, name))
            .OfType<FormField>()
            .Select(field => (placed is null ? Written(entity, field) : new ComponentForm(Edits, field, placed)).Id((placed is null ? "component:" : "given:") + field.Path));

        UiView? AddedForm(AddedComponent one) => Subject.Field(entity, one.Name) is { } field ? Automatic(field, one).Id("added:" + one.Name) : null;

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

    /// <summary>
    /// What's inside a scene or a prefab that an entity places: what it is and the forms of its components. Each edit is of
    /// that one place, and is written in the entity that places it.
    /// </summary>
    /// <param name="inside">The way to it from there, such as <c>flame</c>.</param>
    /// <param name="laid">What it is with the changes.</param>
    private UiView OfInside(SceneEntity owner, string inside, SceneEntity laid, bool naming)
    {
        string source = Named(owner.PlacedScene);
        string from = From(owner.PlacedScene);
        var added = laid.Components.Keys.OrderByDescending(name => name == SceneTransform.Component).Select(name => (Name: name, Path: ScenePath.Join(inside, name))).ToList();
        string[] takenOut = [.. owner.Components.Keys.Where(key => ScenePath.ParentOf(key) == inside && ComponentSubject.IsTakenOut(owner, key))];
        return Parts(
            ScenePath.NameOf(inside),
            "entity-name",
            [
                EditorLook.Note(ScenePath.Join(owner.Path, inside)).LineLimit(2).Id("entity-path"),
                EditorLook.Note($"From {source}. What you change here is changed in {owner.Name} only.").LineLimit(4).Id("inside-note"),
                new HStack(VerticalAlignment.Center, 8f)
                {
                    new Button($"Select {owner.Name}", () => Session.Select(owner.Path, reveal: true)) { Style = ButtonStyle.Secondary }.ControlSize(ControlSize.Small).Id("select-owner"),
                    new PickButton(
                        "Take out",
                        "take-out",
                        () => [.. Components.Removable(owner).Where(path => ScenePath.IsWithin(path, inside))],
                        "Nothing to take out.",
                        path =>
                        {
                            Edits.Settle();
                            Names.TakeOut(owner.Path, path);
                        }),
                }.Padding(6f, 0f, 0f, 0f),
            ],
            [
                .. added.Select(one => Form(one.Name, one.Path)),
                takenOut.Length == 0 ? null : new VStack(HorizontalAlignment.Leading, 8f)
                {
                    EditorLook.Title($"Taken out of {source}"),
                    takenOut.Select(path => Row(ScenePath.NameOf(path), new RemoveComponent(Edits, path, "Put back")).Id("taken-out:" + path)),
                },
                new PickButton(
                    "Add component",
                    "add-component",
                    () => Components.AddableInside(Session.Selected!),
                    "No more components.",
                    name => Edits.Set(Components.Field(owner, ScenePath.Join(inside, name))!, Components.Start(name))),
            ])
            .Id((owner.Path, inside, naming));

        UiView Form(string name, string path)
        {
            if (Components.Field(owner, path) is not { } field)
            {
                return Row(name, FieldLook.Line(JsonValues.OneLine(laid.Components[name]))).Id("given:" + path);
            }

            bool own = owner.Has(path);
            var form = own ? Written(owner, field) : new ComponentForm(Edits, field, from);
            form = form with { Field = name == SceneTransform.Component ? field : field with { Label = name } };
            return (name == SceneTransform.Component ? form with { Look = FormLook.Narrow, Folds = false } : form).Id((own ? "component:" : "given:") + path);
        }
    }

    /// <summary>
    /// What an entity changes of what it places, each with buttons that move it there or take it back, and what can be done
    /// with all of it. Null for one that places nothing.
    /// </summary>
    private VStack? Placed(SceneEntity entity)
    {
        if (entity.PlacedScene is not { } placed)
        {
            return null;
        }

        var changes = PlacedChanges.Of(entity);
        string source = Named(placed);
        return new VStack(HorizontalAlignment.Leading, 8f)
        {
            EditorLook.Title(changes.Count == 0 ? $"The same as {source}" : $"Changed from {source}"),
            changes.Select(change => new ChangeRow(Edits, Commands, Session.Name!, entity.Path, change, source).Id(ChangeRow.IdOf(change))),
            changes.Count == 0 ? (UiView?)null : new HStack(VerticalAlignment.Center, 8f)
            {
                Small("Apply all", "apply-all", $"Move these to {source}, everywhere it's placed", () => Names.Apply(entity.Path)),
                Small("Revert all", "revert-all", $"Have it as {source} has it", () => Names.Revert([entity.Path])),
            },
            new HStack(VerticalAlignment.Center, 8f)
            {
                new PickButton(
                    "Replace",
                    "replace-placed",
                    () => [.. Session.Names.Where(name => name != placed && SceneNames.IsPrefab(name) && Names.CanPlace(name)).Select(SceneNames.Plain)],
                    "No other prefab.",
                    name => Settled(() => Names.Replace(entity.Path, SceneNames.Prefab(name)))),
                Small("Unpack", "unpack-placed", $"Make it this scene's own, so it no longer follows {source}", () => Names.Unpack(entity.Path)),
            },
        };

        UiView Small(string label, string id, string tip, Action run) => new Button(label, () => Settled(run)) { Style = ButtonStyle.Secondary }
            .ControlSize(ControlSize.Small)
            .Tooltip(EditorLook.Tip(tip, Environment.Theme.Colors))
            .Id(id);
    }

    /// <summary>Does something after what's being typed is in the file.</summary>
    private void Settled(Action then)
    {
        Edits.Settle();
        then();
    }

    /// <summary>A button that gives the entity a component, picked from the ones the game has. It starts with the least it has to have.</summary>
    private PickButton Add(SceneEntity entity) => new(
        "Add component",
        "add-component",
        () => Subject.Addable(entity),
        "No more components.",
        name => Edits.Set(Components.Field(entity, name)!, Components.Start(name)));

    /// <summary>
    /// What can be done with what's inside the scene the entity places, in this place only. A change starts with nothing in it,
    /// and its form then has what the scene gives as the defaults.
    /// </summary>
    private HStack Inside(SceneEntity entity) => new(VerticalAlignment.Center, 8f)
    {
        new PickButton(
            "Change inside",
            "change-inside",
            () => Components.Changeable(entity),
            "Nothing more to change.",
            path => Edits.Set(Components.Field(entity, path, bare: true)!, "{}")),
        new PickButton(
            "Take out",
            "take-out",
            () => Components.Removable(entity),
            "Nothing to take out.",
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
            Part(new VStack(HorizontalAlignment.Leading, 3f) { new Text(name).AsTitle(15f).LineLimit(2).Id(nameId), notes.OfType<UiView>() }),
            parts.OfType<UiView>().SelectMany(part => new[] { new Divider(), Part(part) }),
        },
    }
    .Stretched();

    /// <summary>One part of the panel, as wide as the panel is and with room round it.</summary>
    private static UiView Part(UiView part) => part.Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading).Padding(Inset);

    /// <summary>The transform's rows, or a button that adds one, and under either what a command refused to do.</summary>
    /// <param name="added">What says that Super adds it by itself, or null when it doesn't.</param>
    private UiView Transform(SceneEntity entity, AddedComponent? added)
    {
        var transform = Subject.Field(entity, SceneTransform.Component)!;
        bool given = Session.Whole!.Given(entity.Path).ContainsKey(SceneTransform.Component);
        var form = transform.Set is not null ? Written(entity, transform)
            : given ? new ComponentForm(Edits, transform, From(entity.PlacedScene))
            : added is not null ? Automatic(transform, added)
            : null;

        // Where one placing stands is nothing to give the placed scene, which would move every other one too.
        return form is null
            ? new MissingTransform(Edits, transform, "This entity has no transform.")
            : form with { Look = FormLook.Narrow, Folds = false, Apply = null };
    }

    /// <summary>The form of a component that the entity's file writes, with where the rest of it is from when that's over a placed scene's.</summary>
    private ComponentForm Written(SceneEntity entity, FormField field)
    {
        string? source = Session.Whole!.Under(entity.Path, field.Path) is null ? null : Named(entity.PlacedScene);
        return new ComponentForm(Edits, field, null)
        {
            Source = source,
            Apply = source is null ? null : new ApplyToSource(Commands, Session.Name!, entity.Path),
        };
    }

    /// <summary>The form of a component that Super adds by itself, which is in no file before something in it is changed.</summary>
    private ComponentForm Automatic(FormField field, AddedComponent added) => new(Edits, field, ComponentForm.Added)
    {
        About = $"Super adds {field.Path} by itself, as {added.By} needs it. Your file has it once you change something in it.",
        IsQuiet = true,
    };

    /// <summary>What a component reads that's from the scene an entity places.</summary>
    internal static string From(string? placed) => $"From {Named(placed)}";

    /// <summary>A scene or a prefab as a person reads it, without what tells the two apart in a file.</summary>
    private static string Named(string? placed) => placed is null ? "" : SceneNames.Plain(placed);

    /// <summary>What the panel has no field for, such as a component: its name and its value, on one line.</summary>
    internal static UiView Row(string name, UiView value) => new HStack(VerticalAlignment.Center, 8f)
    {
        new Text(name).FontSize(13f).LineLimit(1).Frame(minWidth: NameWidth, alignment: Alignment.Leading).LayoutPriority(1f),
        value,
    }
    .Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading);
}

/// <summary>One thing that an entity changes of what it places, such as <c>flame/pointLight</c>.</summary>
/// <param name="Source">What it places, as a person reads it.</param>
internal sealed record ChangeRow(FieldEdits Edits, ICommandRunner Commands, string Scene, string Entity, string Change, string Source) : UiView
{
    private const float Size = 16f;

    public static string IdOf(string change) => "change:" + change;

    public static string ApplyId(string change) => "apply-change:" + change;

    public static string RevertId(string change) => "revert-change:" + change;

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        return new HStack(VerticalAlignment.Center, 6f)
        {
            FieldLook.Line(Change).Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
            EditorLook.IconButton(IconName.ArrowUp, 10f, Size, Size, $"Move {Change} to {Source}", colors, () => Run(new ApplyToSource(Commands, Scene, Entity).Command(Change)))
                .Tooltip(EditorLook.Tip($"Apply to {Source}, everywhere it's placed", colors)).Id(ApplyId(Change)),
            EditorLook.IconButton(IconName.Close, 10f, Size, Size, $"Take back {Change}", colors, () => Run(SceneValue.Command(Scene, Entity, Change, null)))
                .Tooltip(EditorLook.Tip($"Have it as {Source} has it", colors)).Id(RevertId(Change)),
        };
    }

    private void Run(string command)
    {
        Edits.Settle();
        Commands.Run(command);
    }
}

/// <summary>The part of the panel where the transform would be, with a button that adds one.</summary>
/// <param name="Transform">The transform, which isn't there.</param>
/// <param name="Note">Says so.</param>
internal sealed record MissingTransform(FieldEdits Edits, FormField Transform, string Note) : UiView
{
    protected override UiView Build()
    {
        string? refused = Use(() => Edits.Refused(Transform.Path));
        return new VStack(HorizontalAlignment.Leading, 8f)
        {
            EditorLook.Title(Transform.Label),
            EditorLook.Note(Note),
            new Button("Add transform", () => Edits.Set(Transform, "{}")) { Style = ButtonStyle.Secondary }.ControlSize(ControlSize.Small).Id("add-transform"),
            FieldLook.Refused(refused, Transform.Path, Environment.Theme.Colors),
        };
    }
}

/// <summary>What a check found wrong with the selected entities that no field or component of the form can show.</summary>
internal sealed record EntityProblems(SelectionSubject Subject, FieldEdits Edits) : UiView
{
    public const string ProblemsId = "entity-problems";

    /// <summary>The same, or null when there's nothing to say, which takes no room.</summary>
    public static UiView? In(SelectionSubject subject, FieldEdits edits, bool wrong) => wrong ? new EntityProblems(subject, edits).Padding(3f, 0f, 0f, 0f) : null;

    protected override UiView Build()
    {
        var problems = Use(() => Subject.Others);
        return new VStack(HorizontalAlignment.Leading, 4f)
        {
            problems.Select((problem, index) =>
                FieldLook.Fixable(new Text(problem.Text).FontSize(12f).Foreground(Environment.Theme.Colors.Destructive), $"entity-fix:{index}", problem.Fix, Edits)!),
        }
        .Id(ProblemsId);
    }
}
