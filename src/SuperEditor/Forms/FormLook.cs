namespace SuperEditor.Forms;

/// <summary>How a form is laid out.</summary>
/// <param name="LabelWidth">The room for the labels, so the controls start at the same place.</param>
/// <param name="VectorsBeside">Whether a vector's numbers fit beside its label. They go under it otherwise.</param>
public sealed record FormLook(float LabelWidth, bool VectorsBeside)
{
    /// <summary>Whether it's the cell of a table, which has room for the value and nothing beside it.</summary>
    public bool InCell { get; init; }

    /// <summary>
    /// Whether what's typed waits until the field is left, as in a table that's sorted by its values, where the row would
    /// go elsewhere with every letter. Anywhere else a value changes as it's typed.
    /// </summary>
    public bool Waits { get; init; }

    /// <summary>For fields of any name.</summary>
    public static FormLook Wide { get; } = new(92f, VectorsBeside: false);

    /// <summary>For fields whose names are short, such as a transform's.</summary>
    public static FormLook Narrow { get; } = new(48f, VectorsBeside: true);
}
