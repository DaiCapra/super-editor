using System.Numerics;
using Super.Ui;

namespace SuperEditor.Forms;

/// <summary>The item of a list that a drag carries.</summary>
internal sealed record CarriedItem(string List, int Index);

/// <summary>
/// One item of a list in the form: a handle to move it by, and its field. One that's dropped on another takes that
/// one's place, and the ones between them move up or down by one.
/// </summary>
/// <param name="Count">How many items the list has.</param>
/// <param name="InTable">Whether it's a row of a <see cref="ListTable"/>, and not a form.</param>
internal sealed record ListItem(FieldEdits Edits, FormField List, FormField Item, FormLook Look, int Index, int Count, bool InTable) : UiView
{
    internal const float HandleWidth = 10f;

    /// <summary>The room between the handle and the item.</summary>
    internal const float HandleGap = 4f;

    /// <summary>The id of the handle of the item at a path.</summary>
    public static string HandleId(string path) => "move:" + path;

    protected override UiView Build()
    {
        bool canClear = Count > List.Schema.MinItems;
        UiView field = InTable ? new ListTableRow(Edits, Item, canClear) : new FieldRow(Edits, Item, Look, CanSet: true, canClear);
        var row = field.Id(FieldLook.RowId(Item.Path));
        if (Count < 2)
        {
            return row;
        }

        // It's lit while the mouse is over it, which during a drag says where the item would go.
        var colors = Environment.Theme.Colors;
        return new Hoverable(over => new HStack(VerticalAlignment.Top, HandleGap)
        {
            Handle(over, colors),
            row.Frame(maxWidth: UiExtensions.Infinity),
        }
        .Background(over ? colors.Hover : default)
        .CornerRadius(3f))
        .DropTarget<CarriedItem>(carried => Edits.Move(List, carried.Index, Index), carried => carried.List == List.Path && carried.Index != Index);
    }

    private UiView Handle(bool over, ThemeColors colors)
    {
        var ink = over ? colors.Foreground : colors.MutedForeground;
        return new Canvas(draw =>
        {
            // Two columns of dots, as handles have everywhere.
            for (int i = 0; i < 6; i++)
            {
                draw.Circle(new Vector2(3f + i % 2 * 4f, FieldLook.Height / 2f + (i / 2 - 1) * 4f), 1f, ink);
            }
        })
        .Frame(HandleWidth, FieldLook.Height)
        .Semantics(UiRole.Button, $"Move {Item.Label}")
        .Draggable(new CarriedItem(List.Path, Index), EditorLook.Tip(Item.Label, colors))
        .ContextMenu(
        [
            new MenuItem("Move up", () => Edits.Move(List, Index, Index - 1)) { Disabled = Index == 0 },
            new MenuItem("Move down", () => Edits.Move(List, Index, Index + 1)) { Disabled = Index == Count - 1 },
        ])
        .Id(HandleId(Item.Path));
    }
}
