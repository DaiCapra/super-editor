using Super.Ui;
using SuperEditor.Fonts;

namespace SuperEditor.Logging;

/// <summary>
/// The rows of the log, whose first child is what shows. The others are texts that show nowhere, and are there for
/// <see cref="LogLetters"/> to learn how wide they are. It also tells the selection where the rows are in the window.
/// </summary>
internal sealed record LogText(LogSelection Selection, IReadOnlyList<string> Measured) : LayoutView
{
    /// <summary>The rows with the letters in these lines measured.</summary>
    public static UiView Of(LogSelection selection, UiView rows, IEnumerable<string> lines)
    {
        var missing = selection.Letters.Missing(lines);
        return new LogText(selection, missing) { rows, missing.Select(text => new Text(text).Font(EditorFonts.Mono).FontSize(LogRow.TextSize).Opacity(0f)) };
    }

    protected override UiSize Measure(LayoutChildren children, Proposal proposal) => children.Measure(0, proposal);

    protected override void Place(LayoutChildren children, UiRect frame)
    {
        Selection.Area = frame;
        children.Place(0, frame);
        for (int i = 0; i < Measured.Count; i++)
        {
            Selection.Letters.Learn(Measured[i], children.Measure(i + 1, default).Width);
        }
    }
}
