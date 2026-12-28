using Super.Ui;

namespace SuperEditor.Hierarchy;

/// <summary>
/// The hierarchy: the open scene's entities as a tree, each under its parent, with the one that's selected marked.
/// A click selects an entity, with Ctrl or Shift along with others, and the arrow beside one with children shows or
/// hides them. A double click points the scene view's camera at an entity. An entity dragged onto another goes under it, and one dragged onto the empty part goes to the top of the
/// scene, with the other selected ones when it's one of them. A right click on the empty part adds an entity or places a scene.
/// While a game runs, the entities that only the game has are among them, and quieter.
/// </summary>
public sealed record HierarchyPanel(SceneSession Session, HierarchyTree Rows, HierarchyEdits Edits, HierarchyClicks Clicks) : UiView
{
    public const float RowHeight = 24f;
    public const float HeaderHeight = 36f;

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
        var rows = Use(() => Rows.Rows);
        int reveals = Use(() => Rows.Reveals);
        var names = Use(() => Session.Names);
        var content = Tree(rows, names, reveals).Stretched();
        return EditorLook.Panel(content, Environment.Theme.Colors).Id("hierarchy");
    }

    /// <summary>What can be added at the top of the scene: an entity, or one that places another scene.</summary>
    private MenuItem[] Additions(IReadOnlyList<string> names)
    {
        var scenes = names.Where(name => name != Session.Name).Select(name => new MenuItem($"Place {name}", () => Edits.Place(name))).ToArray();
        var entity = new MenuItem("Add entity", () => Edits.Add(null));
        return scenes.Length == 0 ? [entity] : [entity, MenuItem.Divider, .. scenes];
    }

    private UiView Tree(IReadOnlyList<HierarchyRow> rows, IReadOnlyList<string> names, int reveals)
    {
        string? note = Session switch
        {
            { Name: null, Folder: null } => "No scene open.",
            { Name: null, Names.Count: > 0 } => "No scene open.",
            { Name: null } => "No scenes.",
            { Scene: null } => "Couldn't read the scene.",
            _ => null,
        };
        if (note is not null && rows.Count == 0)
        {
            return EditorLook.Note(note, 13f).Padding(12f).Id("hierarchy-note");
        }

        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            EditorLook.Rows(rows, row => new HierarchyRowView(Session, Rows, Edits, Clicks, row), row => row.Path == Rows.Revealed, reveals)
                .Frame(maxWidth: UiExtensions.Infinity, maxHeight: rows.Count * RowHeight, alignment: Alignment.TopLeading)
                .LayoutPriority(1f),
            Empty(names),
        }
        .Stretched();
    }

    /// <summary>
    /// The empty part under the rows. There's a row's worth of it even when the rows need all the room, so there's
    /// always somewhere to drop an entity that's to go to the top of the scene, and to right click for adding one.
    /// </summary>
    private UiView Empty(IReadOnlyList<string> names) => new VStack()
        .Frame(minHeight: RowHeight, maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity)
        .Background(Environment.Theme.Colors.Surface)
        .DropTarget<CarriedEntity>(carried => Edits.Move(Edits.With(carried.Path), null), carried => HierarchyEdits.CanMove(Edits.With(carried.Path), null))
        .ContextMenu(Additions(names))
        .Id(EmptyId);
}
