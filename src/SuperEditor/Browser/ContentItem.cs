using SuperEditor.Commands;

namespace SuperEditor.Browser;

/// <summary>What a file in the content folder is, as far as the content browser tells them apart.</summary>
public enum FileKind
{
    Folder,
    Model,
    Texture,
    Sound,
    Scene,

    /// <summary>A thing to place in scenes, in a file like a scene's.</summary>
    Prefab,

    /// <summary>A record of one of the project's catalogs.</summary>
    Record,
    Font,

    /// <summary>Any other file, such as the settings for how a model is cooked.</summary>
    Other,
}

/// <summary>A file or a folder in the project's content folder, as the content browser shows it.</summary>
/// <param name="Path">Its path from the content folder, such as <c>models/axe.glb</c>.</param>
/// <param name="Size">How many bytes a file has.</param>
/// <param name="Changed">When a file was last written, in UTC.</param>
public sealed record ContentItem(string Path, FileKind Kind, long Size = 0, DateTime Changed = default)
{
    /// <summary>What it's called in its folder, with a file's extension.</summary>
    public string Name => ContentFiles.NameOf(Path);

    /// <summary>The folder it's in, by its path from the content folder, which itself is an empty text.</summary>
    public string Folder => ContentFolder.Above(Path);
}
