namespace SuperEditor.Browser;

/// <summary>A file that's being dragged out of the content browser.</summary>
/// <param name="Path">Its path from the content folder, such as <c>models/axe.glb</c>.</param>
public sealed record CarriedFile(string Path, FileKind Kind);
