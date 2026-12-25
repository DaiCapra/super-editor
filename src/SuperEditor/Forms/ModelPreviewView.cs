using Super;
using Super.Ui;
using SuperEditor.SceneView;

namespace SuperEditor.Forms;

/// <summary>A model turning over the names to pick from, or why it can't be shown.</summary>
/// <param name="Model">Which one, or null or nothing for none.</param>
internal sealed record ModelPreviewView(ModelPreview Preview, string? Model) : UiView
{
    protected override UiView Build()
    {
        // Super asks this again on every update for as long as this shows, and that's what keeps the model turning.
        var (picture, note) = Use(() => string.IsNullOrEmpty(Model) ? default : Preview.Look(Model));
        var colors = Environment.Theme.Colors;
        UiView view = picture is null ? new Rectangle().Fill(colors.Background) : new Image(picture);
        view = view.Frame(width: ModelPreview.Width, height: ModelPreview.Height);
        return (note is null ? view : view.Overlay(EditorLook.Note(note).Padding(12f)))
            .CornerRadius(Environment.Theme.RadiusSmall)
            .Id("model-preview");
    }
}
