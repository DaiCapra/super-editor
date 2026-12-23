using Super.Ui;

namespace SuperEditor.Hierarchy;

/// <summary>
/// The hierarchy: the open scene's entities as a tree, each under its parent, with the one that's selected marked.
/// A click selects an entity and the arrow beside one with children shows or hides them.
/// </summary>
public sealed record HierarchyPanel(SceneSession Session) : UiView
{
    public const float RowHeight = 24f;
    public const float HeaderHeight = 36f;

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

        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            Header(names),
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
            EditorLook.Title("Hierarchy"),
            new Spacer(),
        };

        // With no other scene there's nothing to choose between, and the scene view already says which is open.
        if (Session.Name is { } open && names.Any(name => name != open))
        {
            var scenes = names.Select(name => new MenuItem(name, () => Session.Open(name)) { Checked = name == open }).ToArray();
            row.Add(new Menu(open, scenes).ControlSize(ControlSize.Small).Id("scenes"));
        }

        return row.Padding(0f, 6f, 0f, 12f).Frame(height: HeaderHeight, maxWidth: UiExtensions.Infinity);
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

        return new ScrollView(Offset: RevealOffset(rows, reveals))
        {
            new LazyVStack<HierarchyRow>(rows, row => new HierarchyRowView(Session, row), RowHeight),
        }
        .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading);
    }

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
