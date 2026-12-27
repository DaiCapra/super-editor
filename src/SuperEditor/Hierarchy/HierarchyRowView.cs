using Super.Ui;

namespace SuperEditor.Hierarchy;

/// <summary>The entity a drag in the hierarchy carries. When it's one of several selected ones, they all go where it goes.</summary>
internal sealed record CarriedEntity(string Path);

/// <summary>One entity's row in the hierarchy, with a field in place of its name while that's being typed.</summary>
internal sealed record HierarchyRowView(SceneSession Session, HierarchyEdits Edits, HierarchyClicks Clicks, HierarchyRow Row) : UiView
{
    protected override UiView Build()
    {
        // What the menu and a drag are of is other entities when others are selected along with this one.
        bool selected = Use(() => Session.IsSelected(Row.Path) ? Session.Selection : null) is not null;
        var colors = Environment.Theme.Colors;
        if (Row.Placed)
        {
            return Placed(colors);
        }

        if (Use(() => Edits.Renaming == Row.Path))
        {
            return Line(new NameField(Edits, Row.Name, HierarchyPanel.NameId), selected, hovered: false, colors).Id(HierarchyPanel.RowId(Row.Path));
        }

        var name = TreeRow.Name(Row.Name, EditorLook.RowInk(selected, colors));
        var all = Edits.With(Row.Path);
        return EditorLook.Clickable(look => Line(name, selected, look.Hovered, colors), () => Clicks.Click(Row.Path))
            .Semantics(UiRole.Option, Row.Name, Row.Note, selected)
            .Draggable(new CarriedEntity(Row.Path), EditorLook.Tip(all.Count > 1 ? $"{all.Count} entities" : Row.Name, colors))
            .DropTarget<CarriedEntity>(dropped => Edits.Move(Edits.With(dropped.Path), Row.Path), dropped => HierarchyEdits.CanMove(Edits.With(dropped.Path), Row.Path))
            .ContextMenu(Actions(all, selected ? Session.Selection : all))
            .Id(HierarchyPanel.RowId(Row.Path));
    }

    /// <summary>The row of an entity inside a placed scene. It's that scene's own, so a click selects the entity of this scene that brought it here.</summary>
    private UiView Placed(ThemeColors colors)
    {
        string owner = Scenes.WholeScene.OwnerOf(Row.Path);
        string inside = Scenes.WholeScene.PathInside(Row.Path)!;
        var name = TreeRow.Name(Row.Name, Row.TakenOut ? colors.MutedForeground with { A = 0.5f } : colors.MutedForeground);
        var action = Row.TakenOut
            ? new MenuItem($"Put back in {owner}", () => Edits.PutBack(owner, inside))
            : new MenuItem($"Take out of {owner}", () => Edits.TakeOut(owner, inside));
        return EditorLook.Clickable(look => Line(name, selected: false, look.Hovered, colors), () => Clicks.Click(owner, Row.Path))
            .Semantics(UiRole.Option, Row.Name, Row.TakenOut ? "Taken out of a placed scene" : "In a placed scene")
            .ContextMenu([action])
            .Id(HierarchyPanel.RowId(Row.Path));
    }

    /// <summary>What can be done with the entity. On one of several that are selected, all but renaming it, adding under it and what's done with scenes are of them all.</summary>
    /// <param name="all">The entities that take everything selected along when they're copied, moved or removed.</param>
    /// <param name="each">Every selected entity, as each is snapped by itself, also one under another.</param>
    private MenuItem[] Actions(IReadOnlyList<string> all, IReadOnlyList<string> each) =>
    [
        new MenuItem("Rename", () => Edits.Rename(Row.Path)) { Shortcut = "F2" },
        new MenuItem("Duplicate", () => Edits.Duplicate(all)) { Shortcut = "Ctrl+D" },
        new MenuItem("Snap to grid", () => Edits.Snap(each)) { Shortcut = "Ctrl+G", Disabled = !each.Any(Edits.CanSnap) },
        new MenuItem("Add an entity under it", () => Edits.Add(Row.Path)),
        .. Edits.OpensOn(Row.Path) is { } placed ? [new MenuItem($"Open {placed}", () => Session.Open(placed))] : Array.Empty<MenuItem>(),
        new MenuItem("Make this a scene", () => Edits.MakeScene(Row.Path)),
        new MenuItem("Move to the top", () => Edits.Move(all, null)) { Disabled = !HierarchyEdits.CanMove(all, null) },
        MenuItem.Divider,
        new MenuItem(all.Count == 1 ? "Delete" : $"Delete {all.Count} entities", () => Edits.Remove(all)) { Shortcut = "Del", Destructive = true },
    ];

    /// <summary>The row: the arrow, the icon of what the entity is, its name or the field for that, and its note.</summary>
    private UiView Line(UiView name, bool selected, bool hovered, ThemeColors colors) =>
        TreeRow.Line(Row.HasChildren ? TreeRow.Arrow(Row.Name, Row.Open, selected, () => Session.Toggle(Row.Path), colors).Id(HierarchyPanel.ArrowId(Row.Path)) : null,
            Row.Kind, name, Row.Note, Row.Depth, selected, hovered, colors);
}
