using SuperEditor.Live;
using SuperEditor.Scenes;

namespace SuperEditor.Hierarchy;

/// <summary>
/// The rows of the hierarchy: the open scene's entities and, while a game runs, those that only the game has, such as an
/// enemy its code made. Each of those is under its parent, after what the scene has there. It also knows how the arrow
/// keys go through them all.
/// </summary>
/// <param name="live">The running game, or null where none can show.</param>
public sealed class HierarchyTree(SceneSession session, LiveView? live = null)
{
    private IReadOnlyList<HierarchyRow> _rows = [];
    private (IReadOnlyList<HierarchyRow>? Scene, int Shape, int Folds, int Revision) _rowsOf;

    /// <summary>Every row that shows, from the top down.</summary>
    public IReadOnlyList<HierarchyRow> Rows
    {
        get
        {
            if (live is null)
            {
                return session.Rows;
            }

            var of = (session.Rows, live.Game.World.Shape, live.Folds, session.Revision);
            if (_rowsOf != of)
            {
                _rowsOf = of;
                _rows = List(live);
            }

            return _rows;
        }
    }

    /// <summary>The path or the id of the row to scroll to, or null to leave them where they are.</summary>
    public string? Revealed => live?.Revealed ?? session.Revealed;

    /// <summary>Another number each time a row is to be scrolled to.</summary>
    public int Reveals => session.Reveals + (live?.Reveals ?? 0);

    /// <summary>Whether a row is of something that's selected.</summary>
    public bool IsSelected(HierarchyRow row) => row.InGame ? live!.Selected == row.Path
        : session.IsSelected(row.Path) || IsShown(row);

    /// <summary>Whether a row is of something inside a placed scene that's selected in the running game.</summary>
    private bool IsShown(HierarchyRow row) => row.Placed && live is { OnlyInGame: true, Selected: { } id } && live.Origins.KeyOf(id) == row.Path;

    public void Select(HierarchyRow row, bool reveal = false)
    {
        if (row.InGame)
        {
            live!.Select(row.Path, reveal);
        }
        else
        {
            session.Select(row.Path, reveal);
        }
    }

    public void SelectNone()
    {
        if (live is { Showing: true })
        {
            live.Select(null);
        }
        else
        {
            session.Select(null);
        }
    }

    /// <summary>Shows what's under a row, or hides it when it shows.</summary>
    public void Toggle(HierarchyRow row)
    {
        if (session.Filter.Length > 0)
        {
            return;
        }

        if (row.InGame)
        {
            live!.Toggle(row.Path);
        }
        else
        {
            session.Toggle(row.Path);
        }
    }

    /// <summary>
    /// Selects the row this many below the selected one, or above it for a negative number, stopping at the ends. With
    /// <paramref name="extend"/> it's every row in between, of which only the scene's own can be selected together.
    /// </summary>
    public void Step(int step, bool extend = false)
    {
        if (extend && live is not { OnlyInGame: true })
        {
            if (HierarchyRows.Step([.. session.Rows.Where(row => !row.Placed && !row.Context).Select(row => row.Path)], session.Selected, step) is { } path)
            {
                session.SelectTo(path, reveal: true);
            }

            return;
        }

        var rows = Rows.Where(row => !row.TakenOut).ToList();
        int at = rows.FindIndex(IsCurrent);
        int to = at < 0 ? (step > 0 ? 0 : rows.Count - 1) : Math.Clamp(at + step, 0, rows.Count - 1);
        if (rows.ElementAtOrDefault(to) is { } row)
        {
            Select(row, reveal: true);
        }
    }

    /// <summary>Opens the selected row, as the right arrow does in a tree. When it's open already, the first row under it is selected.</summary>
    public void Open()
    {
        if (Current is not { HasChildren: true } row)
        {
            return;
        }

        if (!row.Open)
        {
            Toggle(row);
        }
        else if (Under(row).FirstOrDefault(under => !under.TakenOut) is { } child)
        {
            Select(child, reveal: true);
        }
    }

    /// <summary>Closes the selected row, as the left arrow does in a tree. When nothing shows under it, its parent is selected.</summary>
    public void Close()
    {
        if (Current is not { } row)
        {
            // What's selected can be folded away, under a parent that isn't.
            if (session.Selected is { } hidden && ScenePath.ParentOf(hidden) is { } above)
            {
                session.Select(above, reveal: true);
            }

            return;
        }

        // A search has everything open, so there's nothing to close.
        if (row is { HasChildren: true, Open: true } && session.Filter.Length == 0)
        {
            Toggle(row);
        }
        else if (Rows.TakeWhile(other => other != row).LastOrDefault(other => other.Depth < row.Depth) is { } parent)
        {
            Select(parent, reveal: true);
        }
    }

    /// <summary>The row of what's selected, or null when nothing is or it's folded away.</summary>
    private HierarchyRow? Current => Rows.FirstOrDefault(IsCurrent);

    /// <summary>Of several that are selected, it's the one that was picked last.</summary>
    private bool IsCurrent(HierarchyRow row) => row.InGame ? IsSelected(row) : row.Path == session.Selected || IsShown(row);

    private IEnumerable<HierarchyRow> Under(HierarchyRow row) => Rows.SkipWhile(other => other != row).Skip(1).TakeWhile(under => under.Depth > row.Depth);

    private List<HierarchyRow> List(LiveView live)
    {
        bool searches = session.Filter.Length > 0;
        var scene = searches ? session.UnfoldedRows : session.Rows;
        var rows = new List<HierarchyRow>(scene.Count);

        // The scene's rows that have some of the game's to come after everything else under them, the deepest on top.
        var open = new Stack<HierarchyRow>();
        foreach (var row in scene)
        {
            Finish(row.Depth);
            if (row.TakenOut || live.RowsUnder(row.Path).Count == 0)
            {
                rows.Add(row);
                continue;
            }

            var holder = row with { HasChildren = true, Open = searches || !session.IsCollapsed(row.Path) };
            rows.Add(holder);
            if (holder.Open)
            {
                open.Push(holder);
            }
        }

        Finish(0);
        Add("", 0);
        return searches ? [.. HierarchyRows.Matching(rows, session.Filter)] : rows;

        void Finish(int depth)
        {
            while (open.TryPeek(out var holder) && holder.Depth >= depth)
            {
                open.Pop();
                Add(holder.Path, holder.Depth + 1);
            }
        }

        void Add(string key, int depth) => rows.AddRange(live.RowsUnder(key)
            .Select(row => new HierarchyRow(row.Id, row.Name, depth + row.Depth, row.Kind, null, row.HasChildren, row.Open) { InGame = true }));
    }
}
