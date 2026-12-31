using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Live;
using SuperEditor.Scenes;

namespace SuperEditor.Hierarchy;

/// <summary>
/// The hierarchy: the open scene's entities as a tree, each under its parent, with the one that's selected marked.
/// A click selects an entity, with Ctrl or Shift along with others, and the arrow beside one with children shows or
/// hides them. A double click points the scene view's camera at an entity. An entity dragged onto another goes under
/// it, and one dragged onto the empty part goes to the top of the scene, with the other selected ones when it's one of
/// them. A right click on the empty part adds an entity or places a prefab or a scene, and one of those can be dragged
/// here from the files.
/// The field over the rows searches the names, and shows what matches with what it's under.
/// While a game runs, the entities that only the game has are among them, and quieter.
/// </summary>
public sealed record HierarchyPanel(SceneSession Session, HierarchyTree Rows, HierarchyEdits Edits, HierarchyClicks Clicks) : UiView
{
    public const float RowHeight = 24f;
    public const float HeaderHeight = 36f;

    /// <summary>How many of the values that would be kept are listed.</summary>
    private const int MostShown = 15;

    /// <summary>The id of the field an entity's name is typed in.</summary>
    public const string NameId = "hierarchy-name";

    /// <summary>The ids of the search field over the rows and of the button that empties it.</summary>
    public const string SearchId = "hierarchy-search";
    public const string ClearId = "hierarchy-search-clear";

    /// <summary>The id of the empty part under the rows.</summary>
    public const string EmptyId = "hierarchy-empty";

    /// <summary>The id of the row for the entity at a path.</summary>
    public static string RowId(string path) => "entity:" + path;

    /// <summary>The id of the arrow that shows and hides the children of the entity at a path.</summary>
    public static string ArrowId(string path) => "fold:" + path;

    /// <summary>The id of the dot on the row of an entity that's changed here from what a placed scene or a prefab has.</summary>
    public static string ChangedId(string path) => "changed:" + path;

    /// <summary>What keeps the running game's values of an entity in the scene, or null where no game runs.</summary>
    public LiveKeep? Keeps { get; init; }

    protected override UiView Build()
    {
        // The rows are other rows after the files are read again and after something is folded.
        Use(() => Session.Revision);
        var rows = Use(() => Rows.Rows);
        int reveals = Use(() => Rows.Reveals);
        var names = Use(() => Session.Names);
        string? asked = Use(() => Keeps?.Asked);
        string filter = Use(() => Session.Filter);
        bool searches = Use(() => Session.Scene is not null) || filter.Length > 0;
        var content = new VStack(HorizontalAlignment.Leading, 0f)
        {
            searches ? new SearchBox("Search", filter, Session.Search, SearchId, ClearId).Padding(8f, 6f) : null,
            Tree(rows, names, reveals).Stretched(),
        }
        .Stretched();
        return EditorLook.Panel(content, Environment.Theme.Colors).Id("hierarchy").Alert(asked is not null, () => Keeps?.GiveUp(), Question(asked));
    }

    /// <summary>Says which values of an entity would be kept, and asks whether to.</summary>
    private Dialog Question(string? asked)
    {
        if (Keeps is null || asked is null)
        {
            return new Dialog("");
        }

        string name = ScenePath.NameOf(WholeScene.PathOf(asked));
        var all = Keeps.Differences;
        if (all.Count == 0)
        {
            return new Dialog($"Nothing to keep for {name}", "The game has nothing for it that the scene can take and hasn't already.");
        }

        var lines = all.Take(MostShown).Select(one => $"{one.Field}: {one.Saved} \u2192 {one.Now}");
        string[] more = all.Count > MostShown ? [$"And {all.Count - MostShown} more."] : [];
        return new Dialog($"Keep these from the game for {name}?", string.Join('\n', lines.Concat(more)))
        {
            Buttons = [new DialogButton("Cancel", Role: DialogRole.Cancel), new DialogButton("Keep", Keeps.Keep)],
        };
    }

    /// <summary>What can be added at the top of the scene: an entity, or one that places a prefab or another scene.</summary>
    private MenuItem[] Additions(IReadOnlyList<string> names)
    {
        var prefabs = names.Where(name => SceneNames.IsPrefab(name) && Edits.CanPlace(name)).Select(name => new MenuItem($"Place {SceneNames.Plain(name)}", () => Edits.Place(name))).ToArray();
        var scenes = names.Where(name => !SceneNames.IsPrefab(name) && Edits.CanPlace(name)).Select(name => new MenuItem($"Place scene {name}", () => Edits.Place(name))).ToArray();
        return
        [
            new MenuItem("Add entity", () => Edits.Add(null)),
            .. prefabs.Length == 0 ? prefabs : [MenuItem.Divider, .. prefabs],
            .. scenes.Length == 0 ? scenes : [MenuItem.Divider, .. scenes],
        ];
    }

    private UiView Tree(IReadOnlyList<HierarchyRow> rows, IReadOnlyList<string> names, int reveals)
    {
        string? note = Session switch
        {
            { Name: null, Folder: null } => "No scene open.",
            { Name: null, Names.Count: > 0 } => "No scene open.",
            { Name: null } => "No scenes.",
            { Scene: null } => "Couldn't read the scene.",
            _ when rows.Count == 0 && Session.Filter.Length > 0 => "No matches.",
            _ => null,
        };
        if (note is not null && rows.Count == 0)
        {
            return EditorLook.Note(note, 13f).Padding(12f).Id("hierarchy-note");
        }

        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            EditorLook.Rows(rows, row => new HierarchyRowView(Session, Rows, Edits, Clicks, row) { Keeps = Keeps }, row => row.Path == Rows.Revealed, reveals)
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
        .DropTarget<CarriedFile>(carried => Edits.Place(carried), carried => Edits.CanPlace(carried))
        .DropTarget<CarriedEntity>(carried => Edits.Move(Edits.With(carried.Path), null), carried => Edits.CanMoveToTop(Edits.With(carried.Path)))
        .ContextMenu(Additions(names))
        .Id(EmptyId);
}
