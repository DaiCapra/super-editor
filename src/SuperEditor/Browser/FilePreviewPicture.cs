using Rendition;
using Super;
using Super.Ui;

namespace SuperEditor.Browser;

/// <summary>The selected texture as a picture for the interface, which is let go of once another file is selected or the files are put away.</summary>
internal sealed class FilePreviewPicture(Content content)
{
    /// <summary>A picture with no side longer than this shows its pixels as squares, as it's made bigger to be seen.</summary>
    private const int SmallSide = 128;

    private readonly FilePreviewReading<PictureFile> _file = new(PictureFile.Read);
    private GameImage? _image;

    /// <summary>
    /// Follows the selected texture, or none. Views ask for the picture again after this and before they're drawn, so
    /// none of them still shows the one that's let go of here.
    /// </summary>
    public void Update((ContentItem Item, string File)? selected)
    {
        if (!_file.Follow(selected))
        {
            return;
        }

        if (_image is { } old)
        {
            content.UiImages.Unload(old);
        }

        _image = _file.Value is { Shown: var shown }
            ? content.UiImages.Image(shown.Width, shown.Height, shown.Rgba, Math.Max(shown.Width, shown.Height) <= SmallSide ? TextureFilter.Nearest : TextureFilter.Linear)
            : null;
    }

    public FileLooks Look(ContentItem item) =>
        !_file.Has(item) ? default
        : _file.Value is { } file ? new FileLooks(_image, $"{file.Width} × {file.Height} pixels", SeeThrough: file.SeeThrough)
        : new FileLooks(Note: _file.Problem);
}

/// <summary>A texture's file as it was read.</summary>
/// <param name="Width">How many pixels across the file has.</param>
/// <param name="Height">How many pixels down the file has.</param>
/// <param name="Shown">The picture, made smaller when it's bigger than any window shows it.</param>
/// <param name="SeeThrough">Whether some of its pixels let what's behind them through.</param>
internal sealed record PictureFile(int Width, int Height, ThumbnailPixels Shown, bool SeeThrough)
{
    /// <summary>The longest side a picture is shown with. A bigger one would take the GPU's memory and time for nothing.</summary>
    private const int LongestSide = 2048;

    public static PictureFile Read(string name, string file)
    {
        var picture = GeneratedTexture.Decode(File.ReadAllBytes(file), name);
        bool seeThrough = false;
        for (int i = 3; i < picture.Pixels.Length && !seeThrough; i += 4)
        {
            seeThrough = picture.Pixels[i] < byte.MaxValue;
        }

        return new PictureFile(picture.Width, picture.Height, new ThumbnailPixels(picture.Width, picture.Height, picture.Pixels).Fit(LongestSide), seeThrough);
    }
}
