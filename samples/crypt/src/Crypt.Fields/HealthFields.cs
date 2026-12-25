using System.Text.Json;
using Super.Ui;
using SuperEditor.Fields;

namespace Crypt.Fields;

/// <summary>
/// A few points of health, such as what a swing of an axe takes, as a row of pips to click. In the game's code it's a
/// whole number with <c>[Range(0, 10), Unit("hp")]</c>. One that can be more than ten is left to the editor's own.
/// </summary>
public sealed class HealthFields : IFieldEditor
{
    private const int MostPips = 10;

    public bool Edits(IFieldSchema schema) =>
        schema.IsOnly("integer") && !schema.AllowsNull
        && schema.Hint("unit") is { ValueKind: JsonValueKind.String } unit && unit.ValueEquals("hp")
        && Whole(schema.Says("minimum")) == 0 && Whole(schema.Says("maximum")) is >= 1 and <= MostPips;

    public UiView Beside(IField field) => new HealthPips(field, Whole(field.Schema.Says("maximum"))!.Value);

    /// <summary>A whole number, or null for anything else.</summary>
    internal static int? Whole(JsonElement? value) => value is { ValueKind: JsonValueKind.Number } number && number.TryGetInt32(out int whole) ? whole : null;
}

/// <summary>The pips, lit up to the value. A click on one sets that many, and one on the last that's lit takes it away.</summary>
internal sealed record HealthPips(IField Field, int Most) : UiView
{
    private const float Height = 24f;

    /// <summary>How wide a pip is with the room round it. A cell of a table has less for them.</summary>
    private float Width => Field.InCell ? 9f : 13f;

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        int lit = HealthFields.Whole(Field.Value) ?? 0;

        // What the file has is said too when the pips can't show it, such as 30.
        string? said = Field.Mixed ? "Mixed" : HealthFields.Whole(Field.Value) is >= 0 and var number && number <= Most ? null : Field.Value?.GetRawText();
        return new HStack(VerticalAlignment.Center, 0f)
        {
            Enumerable.Range(1, Most).Select(pip => Pip(pip, lit, colors)),
            said is null ? null : new Text(said).FontSize(12f).Foreground(colors.MutedForeground).LineLimit(1).Padding(0f, 0f, 0f, 6f),
        }
        .Semantics(UiRole.Slider, Field.Label, Field.Value?.GetRawText())
        .Id(Field.Id);
    }

    private UiView Pip(int pip, int lit, ThemeColors colors) =>
        new Pressable(
            look => new Circle()
                .Fill(look.Hovered ? colors.Foreground : pip <= lit ? colors.Destructive : colors.Input)
                .Frame(width: Width - 3f, height: Width - 3f)
                .Frame(width: Width, height: Height),
            () => Field.Set($"{(pip == lit ? pip - 1 : pip)}")) { Focusable = false }
        .Semantics(UiRole.Button, $"{Field.Label} {pip}", isChecked: pip <= lit)
        .Id($"{Field.Id}:{pip}");
}
