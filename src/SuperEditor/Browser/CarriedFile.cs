using Super.Ui;

namespace SuperEditor.Browser;

/// <summary>A file that's being dragged out of the content browser.</summary>
/// <param name="Path">Its path from the content folder, such as <c>models/axe.glb</c>.</param>
public sealed record CarriedFile(string Path, FileKind Kind);

/// <summary>What's under the mouse while a file is dragged: its name. The interface only makes this during a drag, which is how the rest hears of one.</summary>
internal sealed record CarriedFileTip(ContentBrowser Files, CarriedFile File, string Name) : UiView
{
    protected override UiView Build()
    {
        Use(() =>
        {
            Files.Carry(File);
            return 0;
        });
        return EditorLook.Tip(Name, Environment.Theme.Colors);
    }
}
