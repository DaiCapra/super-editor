using Super.Ui;
using SuperEditor.Records;

namespace SuperEditor.Hierarchy;

/// <summary>
/// The hierarchy: the open scene's entities as a tree, each under its parent, with the one that's selected marked.
/// A click selects an entity and the arrow beside one with children shows or hides them. An entity dragged onto another
/// goes under it, and one dragged onto the empty part goes to the top of the scene.
/// </summary>
public sealed record HierarchyPanel(SceneSession Session, HierarchyEdits Edits, RecordSession Records) : UiView
{
    public const float RowHeight = 24f;
    public const float HeaderHeight = 36f;

    /// <summary>The id of the menu that adds an entity or places a scene.</summary>
    public const string AddId = "hierarchy-add";

    /// <summary>The id of the field an entity's name is typed in.</summary>
    public const string NameId = "hierarchy-name";

    /// <summary>The id of the empty part under the rows.</summary>
    public const string EmptyId = "hierarchy-empty";

    /// <summary>How many rows stay in sight above one the list scrolls to, so what it's under shows too.</summary>
    private const int RowsAbove = 3;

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

        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            // A menu picked with the keys gets the keyboard back when it closes. Another header while a name is typed
            // doesn't have it, so it's the name's.
            Header(names).Id(naming),
            new Divider(),
            Tree(reveals),
        }
        .Frame(width: EditorLayout.HierarchyWidth, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
        .Background(Environment.Theme.Colors.Surface)
        .Id("hierarchy");
    }

    private UiView Header(IReadOnlyList<string> names)
    {
        var row = new HStack(VerticalAlignment.Center, 8f)
        {
            new SideTabs(Records),
            new Spacer(),
        };

        if (Session.Scene is not null)
        {
            row.Add(new Menu("Add", Additions(names)).ControlSize(ControlSize.Small).Id(AddId));
        }

        // With no other scene there's nothing to choose between, and the scene view already says which is open.
        if (Session.Name is { } open && names.Any(name => name != open))
        {
            var scenes = names.Select(name => new MenuItem(name, () => Session.Open(name)) { Checked = name == open }).ToArray();
            row.Add(new Menu(open, scenes).ControlSize(ControlSize.Small).Id("scenes"));
        }

        return row.Padding(0f, 6f, 0f, 12f).Frame(height: HeaderHeight, maxWidth: UiExtensions.Infinity);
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
        if (Session.Name is null)
        {
            return Note(Session.Folder is null ? "No scene is open." : "This project has no scenes yet.");
        }

        if (Session.Scene is null)
        {
            return Note("The scene couldn't be read.");
        }

        var rows = Session.Rows;
        if (rows.Count == 0)
        {
            return Note("The scene has no entities.");
        }

        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            new ScrollView(Offset: RevealOffset(rows, reveals))
            {
                new LazyVStack<HierarchyRow>(rows, row => new HierarchyRowView(Session, Edits, row), RowHeight),
            }
            .Frame(maxWidth: UiExtensions.Infinity, maxHeight: rows.Count * RowHeight, alignment: Alignment.TopLeading)
            .LayoutPriority(1f),
            Empty(),
        }
        .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading);
    }

    /// <summary>
    /// The empty part under the rows. There's a row's worth of it even when the rows need all the room, so there's
    /// always somewhere to drop an entity that's to go to the top of the scene.
    /// </summary>
    private UiView Empty() => new VStack()
        .Frame(minHeight: RowHeight, maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity)
        .Background(Environment.Theme.Colors.Surface)
        .DropTarget<CarriedEntity>(carried => Edits.Move(carried.Path, null), carried => HierarchyEdits.CanMove(carried.Path, null))
        .Id(EmptyId);

    /// <summary>
    /// How far down the list is scrolled to show the entity that was selected elsewhere, or null when none was. A
    /// scroll view goes to its offset only when the number is another one, so every second reveal asks for a place a
    /// hair further down, and selecting the same entity twice scrolls back to it twice.
    /// </summary>
    private float? RevealOffset(IReadOnlyList<HierarchyRow> rows, int reveals)
    {
        if (Session.Revealed is not { } path)
        {
            return null;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].Path == path)
            {
                return MathF.Max(i - RowsAbove, 0) * RowHeight + (reveals % 2) * 0.01f;
            }
        }

        return null;
    }

    private static UiView Note(string text) =>
        new Text(text).FontSize(13f).Foreground(Tone.Muted).Padding(12f).Id("hierarchy-note");
}
