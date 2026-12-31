namespace SuperEditor.Forms;

/// <summary>What the running game has for a field that has something else in the file.</summary>
/// <param name="Text">The value in a few words.</param>
/// <param name="Json">What the file would have for it, or null when it can't be kept there.</param>
public sealed record InGameValue(string Text, string? Json);
