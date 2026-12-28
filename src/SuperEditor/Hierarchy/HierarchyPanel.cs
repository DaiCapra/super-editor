using Super.Ui;

namespace SuperEditor.Hierarchy;

/// <summary>
/// The hierarchy: the open scene's entities as a tree, each under its parent, with the one that's selected marked.
/// A click selects an entity, with Ctrl or Shift along with others, and the arrow beside one with children shows or
/// hides them. A double click points the scene view's camera at an entity. An entity dragged onto another goes under it, and one dragged onto the empty part goes to the top of the
/// scene, with the other selected ones when it's one of them.
/// </summary>
public sealed record HierarchyPanel(SceneSession Session, HierarchyEdits Edits, HierarchyClicks Clicks) : UiView
{
    public const float RowHeight = 24f;
    public const float HeaderHeight = 36f;

    /// <summary>The id of the menu that adds an entity or places a scene.</summary>
    public const string AddId = "hierarchy-add";

    /// <summary>The id of the field an entity's name is typed in.</summary>
    public const string NameId = "hierarchy-name";

    /// <summary>The id of the empty part under the rows.</summary>
    public const string EmptyId = "hierarchy-empty";

    /// <summary>The id of the row for the entity at a path.</summary>
    public static string RowId(string path) => "entity:" + path;

    /// <summary>The id of the arrow that shows and hides the children of the entity at a path.</summary>
    public static string ArrowId(string path) => "fold:" + path;

    protected override UiView Build()
    {
        // The rows are other rows after the files are read again and after something is folded.
        Use(() => Session.Revision);
        Use(() => Session.Folds);
        int reveals = Use(() => Session.Reveals);
        var names = Use(() => Session.Names);
        bool naming = Use(() => Edits.Renaming is not null);

        // A menu picked with the keys gets the keyboard back when it closes. Other menus while a name is typed don't
        // have it, so it's the name's.
        var content = new VStack(HorizontalAlignment.Leading, 0f) { Menus(names)?.Id(naming), Tree(reveals) }.Stretched();
        return EditorLook.Panel(content, Environment.Theme.Colors).Id("hierarchy");
    }

    /// <summary>The menus over the tree, on a line of their own as the tabs over them leave no room for a scene's name. It's null for none.</summary>
    private UiView? Menus(IReadOnlyList<string> names)
    {
        // With no other scene there's nothing to choose between, and the scene view already says which is open.
        var scenes = Session.Name is { } open && names.Any(name => name != open)
            ? new Menu(open, [.. names.Select(name => new MenuItem(name, () => Session.Open(name)) { Checked = name == open })]).ControlSize(ControlSize.Small).Id("scenes")
            : null;
        var add = Session.Scene is null ? null : new Menu("Add", Additions(names)).ControlSize(ControlSize.Small).Id(AddId);
        return scenes is null && add is null
            ? null
            : new HStack(VerticalAlignment.Center, 8f) { scenes, new Spacer(), add }.AsHeader();
    }

    /// <summary>What can be added at the top of the scene: an entity, or one that places another scene.</summary>
    private MenuItem[] Additions(IReadOnlyList<string> names)
    {
        var scenes = names.Where(name => name != Session.Name).Select(name => new MenuItem($"Place {name}", () => Edits.Place(name))).ToArray();
        var entity = new MenuItem("Entity", () => Edits.Add(null));
        return scenes.Length == 0 ? [entity] : [entity, MenuItem.Divider, .. scenes];
    }

    private UiView Tree(int reveals)
    {
        string? note = Session switch
        {
            { Name: null, Folder: null } => "No scene is open.",
            { Name: null, Names.Count: > 0 } => "No scene is open.",
            { Name: null } => "This project has no scenes yet.",
            { Scene: null } => "The scene couldn't be read.",
            { Rows.Count: 0 } => "The scene has no entities.",
            _ => null,
        };
        if (note is not null)
        {
            return EditorLook.Note(note, 13f).Padding(12f).Id("hierarchy-note");
        }

        var rows = Session.Rows;
        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            EditorLook.Rows(rows, row => new HierarchyRowView(Session, Edits, Clicks, row), row => row.Path == Session.Revealed, reveals)
                .Frame(maxWidth: UiExtensions.Infinity, maxHeight: rows.Count * RowHeight, alignment: Alignment.TopLeading)
                .LayoutPriority(1f),
            Empty(),
        }
        .Stretched();
    }

    /// <summary>
    /// The empty part under the rows. There's a row's worth of it even when the rows need all the room, so there's
    /// always somewhere to drop an entity that's to go to the top of the scene.
    /// </summary>
    private UiView Empty() => new VStack()
        .Frame(minHeight: RowHeight, maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity)
        .Background(Environment.Theme.Colors.Surface)
        .DropTarget<CarriedEntity>(carried => Edits.Move(Edits.With(carried.Path), null), carried => HierarchyEdits.CanMove(Edits.With(carried.Path), null))
        .Id(EmptyId);
}
