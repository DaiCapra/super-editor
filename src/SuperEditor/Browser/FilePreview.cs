using Super;
using Super.Ui;
using SuperEditor.Play;
using SuperEditor.SceneView;

namespace SuperEditor.Browser;

/// <summary>What there is to see of a file now. All of it is empty while the file is being read.</summary>
/// <param name="Picture">The file's picture, or null when it has none.</param>
/// <param name="Fact">What reading the file told about it, such as how many pixels a texture has.</param>
/// <param name="Note">Why the file can't be shown.</param>
/// <param name="SeeThrough">Whether what's behind the picture shows through parts of it.</param>
public readonly record struct FileLooks(GameImage? Picture = null, string? Fact = null, string? Note = null, bool SeeThrough = false);

/// <summary>What the content browser shows of a file itself: a picture, a model that turns, or a sound to play.</summary>
public sealed class FilePreview(ContentBrowser files, GamePlay play, InnerGames inner, Content content, Audio audio)
{
    /// <summary>
    /// How many pixels the model's picture has for each unit of a small one. The panel and the large preview show the
    /// same picture, as another one for the large preview would keep a person waiting when it opens.
    /// </summary>
    private const int ModelDetail = 4;

    private readonly ModelPreview _model = new(inner, play, ModelDetail);
    private readonly FilePreviewPicture _picture = new(content);

    /// <summary>Whether the selected file shows large, over the files.</summary>
    public bool Large => files.Large;

    /// <summary>The file that shows large, or null when none does.</summary>
    internal ContentItem? Enlarged => files.Large ? files.Item : null;

    /// <summary>The selected sound.</summary>
    internal FilePreviewSound Sound { get; } = new(files, content, audio);

    /// <summary>Has what was read keep up with what's selected, and lets it go once the files are put away. It's called once a tick.</summary>
    /// <param name="shown">Whether there's a place in the window where it shows.</param>
    public void Update(bool shown)
    {
        var item = shown && files.Showing ? files.Item : null;
        _picture.Update(item is { Kind: FileKind.Texture } ? (item, files.FileOf(item)) : null);
        Sound.Update(item is { Kind: FileKind.Sound } ? (item, files.FileOf(item)) : null);
    }

    /// <summary>
    /// What there is to see of a file now. A view asks again on every update for as long as it shows, which is also what
    /// keeps a model turning.
    /// </summary>
    public FileLooks Look(ContentItem item)
    {
        switch (item.Kind)
        {
            case FileKind.Model:
                var (picture, note) = _model.Look(item.Path);
                return new FileLooks(picture, Note: note);
            case FileKind.Texture:
                return _picture.Look(item);
            case FileKind.Sound:
                return Sound.Look(item);
            default:
                return new FileLooks(Note: $"There's no preview of a {FileLook.NameOf(item.Kind).One.ToLowerInvariant()}.");
        }
    }

    /// <summary>Puts the large preview away.</summary>
    internal void Close() => files.Enlarge(false);
}
