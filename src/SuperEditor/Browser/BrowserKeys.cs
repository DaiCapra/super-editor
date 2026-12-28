using Super;
using SuperEditor.Keyboard;
using SuperEditor.Settings;

namespace SuperEditor.Browser;

/// <summary>
/// The keys while the content browser shows: the ones that move through the files, and the ones that open one, look at it
/// large and go back. While a file shows large the arrows still go to the next one.
/// </summary>
internal sealed class BrowserKeys(Input input, ContentBrowser files, FilePreview preview, EditorSettings settings)
{
    /// <summary>Does what the keys ask of the browser.</summary>
    public void Update() => input.DoPressed(
        (Key.Escape, preview.Large, () => files.Enlarge(false)),
        (Shortcuts.Preview.In(settings), preview.Large || (files.Item is { } item && ContentBrowser.CanPreview(item)), () => files.Enlarge(!preview.Large)),
        (Key.Down, true, () => files.Step(files.Columns)),
        (Key.Up, true, () => files.Step(-files.Columns)),
        (Key.Right, !files.IsList || preview.Large, () => files.Step(1)),
        (Key.Left, !files.IsList || preview.Large, () => files.Step(-1)),
        (Key.Enter, files.Item is not null, () => files.Open(files.Item!)),
        (Shortcuts.FolderUp.In(settings), true, files.Up),
        (Key.Escape, true, () => files.Select(null)));
}
