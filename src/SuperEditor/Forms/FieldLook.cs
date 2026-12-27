using System.Text.Json;
using Super.Ui;
using SuperEditor.Checking;
using SuperEditor.Files;

namespace SuperEditor.Forms;

/// <summary>What the controls of the form look like, written down once so that they stay alike.</summary>
internal static class FieldLook
{
    public const float Height = 24f;

    /// <summary>What a field that's null reads.</summary>
    public const string None = "None";

    /// <summary>What a field reads that's of several things with different values.</summary>
    public const string Differs = "Mixed";

    /// <summary>What a part that's folded away says when a field in it has no default and isn't set.</summary>
    public const string MissingInside = "Something in here has to be set.";

    /// <summary>The room before and after the text in a field.</summary>
    public const float Inset = 6f;

    private const float TipWidth = 260f;

    /// <summary>How much of a text is laid out. No more than this fits on a line, and a value can be a whole level.</summary>
    private const int LongestLine = 100;

    /// <summary>The id of a field's row.</summary>
    public static string RowId(string path) => "field:" + path;

    /// <summary>The id of the control for a field.</summary>
    public static string Id(string path) => "edit:" + path;

    /// <summary>A quiet text on one line, with dots when there's more.</summary>
    public static UiView Line(string text) => EditorLook.Note(text.Length > LongestLine ? text[..LongestLine] : text).LineLimit(1);

    /// <summary>A value on one line, or a word for none.</summary>
    public static UiView Value(JsonElement? value) => Line(value is null or { ValueKind: JsonValueKind.Null } ? None : JsonValues.OneLine(value.Value));

    /// <summary>What's wrong with a field, under it, or null when nothing is.</summary>
    public static UiView? Refused(string? problem, string path, ThemeColors colors) =>
        problem is null ? null : new Text(problem).FontSize(12f).Foreground(colors.Destructive).Id("refused:" + path);

    /// <summary>What's wrong with a button beside it that fixes it, or alone when no command is known to.</summary>
    public static UiView? Fixable(UiView? problem, string id, string? fix, FieldEdits edits) => problem is null || fix is null ? problem : new HStack(VerticalAlignment.Top, 6f)
    {
        problem.Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
        new FixButton(id, fix, () => edits.Fix(fix)),
    };

    /// <summary>A label with what the schema says about its field as a tooltip, when that's anything.</summary>
    public static UiView Explained(UiView label, FormField field, ThemeColors colors) =>
        field.About is { } about ? label.Tooltip(EditorLook.Tip(about, colors, TipWidth)) : label;

    /// <summary>The size of the controls in the form, which is smaller than anywhere else.</summary>
    public static UiView Small(UiView control, Theme theme) => control.SmallControls(theme, Height, inset: Inset);
}
