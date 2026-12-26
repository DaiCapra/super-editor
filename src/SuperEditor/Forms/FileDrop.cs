using Super.Ui;
using SuperEditor.Browser;

namespace SuperEditor.Forms;

/// <summary>
/// The line of a field that a file from the content browser can be dropped on, which then names that file. It's lit
/// while one that fits is held over it. A file that doesn't fit changes nothing there, as with any other line.
/// </summary>
/// <param name="Field">The field that's set, or the list that gets one more.</param>
public sealed record FileDrop(FieldEdits Edits, FormField Field, UiView Line) : UiView
{
    private const float Radius = 3f;

    /// <summary>The id of what lights a line up, which is only there meanwhile.</summary>
    public static string LitId(string path) => "drop:" + path;

    /// <summary>The line as it is, or as a place to drop a file on when the field can name one.</summary>
    public static UiView On(FieldEdits edits, FormField field, UiView line) =>
        (field.Schema.FileKind ?? ItemKind(field)) is null ? line : new FileDrop(edits, field, line);

    /// <summary>What a list takes one more of, or null when it's no list or it's full.</summary>
    private static FileKind? ItemKind(FormField field) =>
        field.Schema is { IsVector: false, Items.FileKind: { } kind } && !(field.Count >= field.Schema.MaxItems) ? kind : null;

    protected override UiView Build()
    {
        // The mouse is over a line without a drag too. Super asks what can be dropped only during one, so being asked
        // is what tells the two apart.
        var carried = UseState(new Carried()).Value;
        var drops = UseState(0);
        _ = drops.Value;
        var colors = Environment.Theme.Colors;
        return new Hoverable(over =>
        {
            carried.Fits &= over;
            return Line.Overlay(carried.Fits ? Light(colors) : new Spacer().IgnoresPointer());
        })
        .DropTarget<CarriedFile>(
            file =>
            {
                carried.Fits = false;
                drops.Value++;
                Edits.Drop(Field, file);
            },
            file => carried.Fits = Edits.Dropped(Field, file) is not null);
    }

    private UiView Light(ThemeColors colors) => new VStack()
        .Stretched()
        .Background(EditorLook.Accent with { A = 0.4f })
        .Border(1f, colors.MutedForeground)
        .CornerRadius(Radius)
        .IgnoresPointer()
        .Id(LitId(Field.Path));

    /// <summary>Whether a file that fits is over the line. It's no state, as Super asks for it while it works out what the mouse is over.</summary>
    private sealed class Carried
    {
        public bool Fits { get; set; }
    }
}
