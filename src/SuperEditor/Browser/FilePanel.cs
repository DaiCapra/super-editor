using Super.Ui;
using SuperEditor.Properties;
using SuperEditor.Scenes;

namespace SuperEditor.Browser;

/// <summary>What there is to know about the selected file, in the properties after one was selected.</summary>
public sealed record FilePanel(ContentBrowser Files, FilePreview Preview, FileEdits Edits, PlacedIn PlacedIn) : UiView
{
    public const string OpenId = "file-open";

    /// <summary>The id of the button that shows where a scene places the file.</summary>
    public static string UsedId(string scene) => "file-used:" + scene;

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
        return PropertiesPanel.Parts(item.Name, "file-name", [EditorLook.Note(ContentFolder.InProject(item.Path)).LineLimit(3).Id("file-path")], ContentBrowser.CanPreview(item) ? new FilePreviewView(Preview, item) : null, facts, open, item.Kind is FileKind.Scene or FileKind.Prefab ? Used(item) : null);
    }

    /// <summary>The scenes that place a scene or a prefab. A click on one opens it with those selected.</summary>
    private VStack Used(ContentItem item)
    {
        var used = Use(() => PlacedIn.Of(item.Path));
        return new VStack(HorizontalAlignment.Leading, 8f)
        {
            EditorLook.Title("Used in"),
            used.Count == 0 ? EditorLook.Note("Placed nowhere.").Id("file-unused") : null,
            used.Select(one => new Button($"{SceneNames.Plain(one.Scene)} ({one.Entities.Count})", () => Edits.Show(one.Scene, one.Entities)) { Style = ButtonStyle.Secondary }
                .ControlSize(ControlSize.Small).Id(UsedId(one.Scene))),
        };
    }
}
