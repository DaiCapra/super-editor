using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Keyboard;
using SuperEditor.Live;
using SuperEditor.Scenes;

namespace SuperEditor.Hierarchy;

/// <summary>The entity a drag in the hierarchy carries. When it's one of several selected ones, they all go where it goes.</summary>
internal sealed record CarriedEntity(string Path);

/// <summary>One entity's row in the hierarchy, with a field in place of its name while that's being typed.</summary>
internal sealed record HierarchyRowView(SceneSession Session, HierarchyTree Rows, HierarchyEdits Edits, HierarchyClicks Clicks, HierarchyRow Row) : UiView
{
    /// <summary>What keeps the running game's values of an entity in the scene, or null where no game runs.</summary>
    public LiveKeep? Keeps { get; init; }

    protected override UiView Build()
    {
        // What the menu and a drag are of is other entities when others are selected along with this one.
        bool selected = Use(() => Session.IsSelected(Row.Path) ? Session.Selection : null) is not null;
        bool shown = Use(() => Rows.IsSelected(Row));
        bool inGame = Use(() => Keeps?.Has(Row.Path) == true);
        var colors = Environment.Theme.Colors;
        if (Row.InGame)
        {
            return InGame(colors);
        }

        if (Row.Placed)
        {
            return Placed(colors, inGame);
        }

        if (Use(() => Edits.Renaming == Row.Path))
        {
            return Line(new NameField(Edits, Row.Name, HierarchyPanel.NameId), selected, hovered: false, colors).Id(HierarchyPanel.RowId(Row.Path));
        }

        Use(() => (Shortcuts.Rename.In(Edits.Settings), Shortcuts.Duplicate.In(Edits.Settings), Shortcuts.Snap.In(Edits.Settings), Shortcuts.Delete.In(Edits.Settings)));
        var name = TreeRow.Name(Row.Name, EditorLook.RowInk(shown, colors));
        var all = Edits.With(Row.Path);
        return EditorLook.Clickable(look => Line(name, shown, look.Hovered, colors), () => Clicks.Click(Row))
            .Semantics(UiRole.Option, Row.Name, Row.Note, shown)
            .Draggable(new CarriedEntity(Row.Path), EditorLook.Tip(all.Count > 1 ? $"{all.Count} entities" : Row.Name, colors))
            .DropTarget<CarriedFile>(dropped => Edits.Place(dropped, Row.Path), dropped => Edits.CanPlace(dropped))
            .DropTarget<CarriedEntity>(dropped => Edits.Move(Edits.With(dropped.Path), Row.Path), dropped => HierarchyEdits.CanMove(Edits.With(dropped.Path), Row.Path))
            .ContextMenu(Actions(all, selected ? Session.Selection : all, inGame))
            .Id(HierarchyPanel.RowId(Row.Path));
    }

    /// <summary>The row of an entity that only the running game has. No file does, so all that can be done with it is to add it to the scene.</summary>
    private UiView InGame(ThemeColors colors)
    {
        bool selected = Use(() => Rows.IsSelected(Row));
        bool canAdd = Use(() => Keeps?.CanAdd(Row.Path) == true);
        var name = TreeRow.Name(Row.Name, selected ? colors.Foreground : colors.MutedForeground);
        return EditorLook.Clickable(look => Line(name, selected, look.Hovered, colors), () => Clicks.Click(Row))
            .Semantics(UiRole.Option, Row.Name, "Only in the running game", selected)
            .ContextMenu([new MenuItem("Add to scene", () => Keeps?.Add(Row.Path)) { Disabled = !canAdd }])
            .Id(HierarchyPanel.RowId(Row.Path));
    }

    /// <summary>The row of an entity inside a placed scene. What's changed of it is changed in this place only. One that's taken out is gone, so a click selects what brought it here.</summary>
    private UiView Placed(ThemeColors colors, bool inGame)
    {
        string owner = WholeScene.OwnerOf(Row.Path);
        string inside = WholeScene.PathInside(Row.Path)!;
        bool selected = Use(() => Rows.IsSelected(Row));
        var name = TreeRow.Name(Row.Name, selected ? colors.Foreground : Row.TakenOut ? colors.MutedForeground with { A = 0.5f } : colors.MutedForeground);
        var action = Row.TakenOut
            ? new MenuItem($"Put back in {owner}", () => Edits.PutBack(owner, inside))
            : new MenuItem($"Take out of {owner}", () => Edits.TakeOut(owner, inside));
        return EditorLook.Clickable(look => Line(name, selected, look.Hovered, colors), () => Clicks.Click(Row))
            .Semantics(UiRole.Option, Row.Name, Row.TakenOut ? "Taken out of a placed scene" : Row.Changed ? "In a placed scene, and changed here" : "In a placed scene", selected)
            .ContextMenu([action, .. Kept(inGame)])
            .Id(HierarchyPanel.RowId(Row.Path));
    }

    /// <summary>What can be done with the entity. On one of several that are selected, all but renaming it, adding under it, keeping what the game has and what's done with scenes are of them all.</summary>
    /// <param name="all">The entities that take everything selected along when they're copied, moved or removed.</param>
    /// <param name="each">Every selected entity, as each is snapped by itself, also one under another.</param>
    private MenuItem[] Actions(IReadOnlyList<string> all, IReadOnlyList<string> each, bool inGame) =>
    [
        new MenuItem("Rename", () => Edits.Rename(Row.Path)) { Shortcut = Shortcuts.Rename.Shown(Edits.Settings) },
        new MenuItem("Duplicate", () => Edits.Duplicate(all)) { Shortcut = Shortcuts.Duplicate.Shown(Edits.Settings) },
        new MenuItem("Snap to grid", () => Edits.Snap(each)) { Shortcut = Shortcuts.Snap.Shown(Edits.Settings), Disabled = !each.Any(Edits.CanSnap) },
        .. Kept(inGame),
        new MenuItem("Add child", () => Edits.Add(Row.Path)),
        new MenuItem("Make prefab", () => Edits.MakePrefab(Row.Path)),
        new MenuItem("Move to top level", () => Edits.Move(all, null)) { Disabled = !Edits.CanMoveToTop(all) },
        .. Edits.OpensOn(Row.Path) is { } placed ? OfPlaced(placed) : [],
        MenuItem.Divider,
        new MenuItem(all.Count == 1 ? "Delete" : $"Delete {all.Count} entities", () => Edits.Remove(all)) { Shortcut = Shortcuts.Delete.Shown(Edits.Settings), Destructive = true },
    ];

    /// <summary>Has the scene take what the running game has for the entity, once that was shown. It's not there for one that the game hasn't.</summary>
    private MenuItem[] Kept(bool inGame) => inGame ? [new MenuItem("Keep from game", () => Keeps!.Ask(Row.Path))] : [];

    /// <summary>What can be done with an entity that places a scene or a prefab.</summary>
    private MenuItem[] OfPlaced(string placed) =>
    [
        MenuItem.Divider,
        new MenuItem($"Open {SceneNames.Plain(placed)}", () => Session.Open(placed)),
        new MenuItem("Select all copies", () => Edits.SelectCopies(placed)),
        new MenuItem($"Apply changes to {SceneNames.Plain(placed)}", () => Edits.Apply(Row.Path)) { Disabled = !Row.Changed },
        new MenuItem("Revert changes", () => Edits.Revert([Row.Path])) { Disabled = !Row.Changed },
        new MenuItem("Unpack", () => Edits.Unpack(Row.Path)),
    ];

    /// <summary>The row: the arrow, the icon of what the entity is, its name or the field for that, and its note.</summary>
    private UiView Line(UiView name, bool selected, bool hovered, ThemeColors colors) =>
        TreeRow.Line(Row.HasChildren ? TreeRow.Arrow(Row.Name, Row.Open, selected, () => Rows.Toggle(Row), colors).Id(HierarchyPanel.ArrowId(Row.Path)) : null,
            Row.Kind, name, Row.Note, Row.Depth, selected, hovered, colors, Row.Changed ? HierarchyPanel.ChangedId(Row.Path) : null);
}
