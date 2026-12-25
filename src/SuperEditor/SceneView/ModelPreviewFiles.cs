using Super;

namespace SuperEditor.SceneView;

/// <summary>The content of the game inside a <see cref="ModelPreview"/>: the one model it shows.</summary>
internal sealed class ModelPreviewFiles : IContentFiles
{
    public ModelPreviewData? Model { get; set; }

    public ContentKind? KindOf(string name) => name == Model?.Name ? ContentKind.Model : null;

    public IReadOnlyList<string>? List(string folder) => null;

    public byte[] Read(string name) => Model!.Bytes;
}
