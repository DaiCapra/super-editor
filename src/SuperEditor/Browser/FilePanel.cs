using Super.Ui;
using SuperEditor.Properties;

namespace SuperEditor.Browser;

/// <summary>What there is to know about the selected file, along the right of the window where an entity's properties are while the scene shows.</summary>
public sealed record FilePanel(ContentBrowser Files, FilePreview Preview) : UiView
{
    public const string OpenId = "file-open";

    protected override UiView Build()
    {
        var item = Use(() => Files.Item);
        return PropertiesPanel.Framed(item is null ? PropertiesPanel.Nothing().Id("file-note") : About(item).Id(item.Path), Environment.Theme.Colors);
    }

    private UiView About(ContentItem item)
    {
        var facts = new VStack(HorizontalAlignment.Leading, 8f) { PropertiesPanel.Row("Kind", EditorLook.Note(FileLook.NameOf(item.Kind).One)) };
        if (item.Kind != FileKind.Folder)
        {
            facts.Add(PropertiesPanel.Row("Size", EditorLook.Note(FileLook.Size(item.Size)).Id("file-size")));
            facts.Add(PropertiesPanel.Row("Changed", EditorLook.Note(item.Changed.ToLocalTime().ToString("yyyy-MM-dd HH:mm"))));
        }

        var open = ContentBrowser.CanOpen(item)
            ? new Button("Open", () => Files.Open(item)) { Style = ButtonStyle.Secondary }.ControlSize(ControlSize.Small).Id(OpenId)
            : null;
        return PropertiesPanel.Parts(item.Name, "file-name", [EditorLook.Note(ContentFolder.InProject(item.Path)).LineLimit(3).Id("file-path")], ContentBrowser.CanPreview(item) ? new FilePreviewView(Preview, item) : null, facts, open);
    }
}
