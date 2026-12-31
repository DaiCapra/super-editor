using System.Text.Json;
using Super.Ui;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Properties;
using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>The components of the selected entity that only the running game has, as they are now, with fields that change them there.</summary>
/// <param name="Edits">What's typed in the fields.</param>
/// <param name="Components">What the fields are of, which sends the values to the game.</param>
public sealed record LivePropertiesPanel(LiveView Live, FieldEdits Edits, LiveEdits Components) : UiView
{
    /// <summary>The id of a component's part of the panel.</summary>
    public static string ComponentId(string component) => "live-component:" + component;

    /// <summary>What moves entities in the scene view, which says where a place goes before it's changed. Without it nothing says that.</summary>
    public LiveMoves? Moves { get; init; }

    protected override UiView Build()
    {
        string? selected = Use(() => Live.Selected);
        var entity = Use(() => Live.Entity);
        Use(() => Live.Entity?.Revision);
        var place = Use(() => selected is null ? null : Moves?.PlaceOf(selected));
        string? refused = Use(() => Moves?.Refused);
        int count = Use(() => Live.Selection.Count);
        string? other = Use(() => Live.OtherScene);
        return PropertiesPanel.Framed(Content(selected, entity, place, refused, count, other), Environment.Theme.Colors);
    }

    /// <param name="count">How many are selected. The fields are of the last one.</param>
    /// <param name="other">The scene to open for it, or null when it's from none or that's open.</param>
    private UiView Content(string? selected, LiveEntity? entity, LivePlace? place, string? refused, int count, string? other)
    {
        if (entity is null)
        {
            return selected is null
                ? PropertiesPanel.Nothing()
                : EditorLook.Note("Gone from the game.").Padding(PropertiesPanel.Inset).Id("live-gone");
        }

        UiView?[] notes =
        [
            count > 1 ? EditorLook.Note($"{count} selected. These are the values of {entity.Name}.").LineLimit(2).Id("live-several") : null,
            EditorLook.Note(entity.Path is null ? "Made by the game." : $"From {entity.Scene}.").LineLimit(2).Id("live-origin"),
            other is null ? null : new Button($"Open {SceneNames.Plain(other)}", Live.OpenOtherScene) { Style = ButtonStyle.Secondary }.ControlSize(ControlSize.Small).Id("live-open"),
            EditorLook.Note(place is { Saved: true } ? "Only its place is saved." : "Changes aren't saved.").LineLimit(2).Id("live-unsaved"),
            refused is null ? null : new Text($"The game refused: {refused}").FontSize(12f).Foreground(Environment.Theme.Colors.Warning).LineLimit(6).Id("live-refused"),
        ];
        UiView?[] components = [.. entity.Components.Select(component => Component(component.Key, JsonFiles.Parse(component.Value)))];
        return PropertiesPanel.Parts(entity.Name, "live-name", notes, components).Id(entity.Id);
    }

    /// <summary>
    /// A component's name with a field for each thing in it. One the game has no values for shows what it says instead,
    /// and an entity's parent is said by name, as its id says little.
    /// </summary>
    private VStack Component(string name, JsonElement value)
    {
        UiView? content = value.ValueKind != JsonValueKind.Object ? FieldLook.Line(Shown(value))
            : name == LiveWorld.Parent && Live.Entity?.Parent is { } parent ? FieldLook.Line(Named(parent))
            : value.EnumerateObject().Any() ? Form(Components.Field(name, value))
            : null;
        return new VStack(HorizontalAlignment.Leading, 6f) { EditorLook.Title(name).Id(ComponentId(name)), content };
    }

    private FieldForm Form(FormField component) =>
        new(Edits, component.Schema, component.Set!.Value, component.Path == LiveWorld.Transform ? FormLook.Narrow : FormLook.Wide, component);

    /// <summary>An entity by its name, with its id after that.</summary>
    private string Named(string id) => Live.Game.World.Entities.TryGetValue(id, out var entity) ? $"{entity.Name} {id}" : id;

    /// <summary>A value for a person to read, so a text has no quotes.</summary>
    private static string Shown(JsonElement value) => JsonValues.TextOf(value) ?? JsonValues.Spaced(value);
}
