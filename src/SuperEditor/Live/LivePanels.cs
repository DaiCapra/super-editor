using System.Text.Json;
using Super.Ui;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;
using SuperEditor.Properties;

namespace SuperEditor.Live;

/// <summary>
/// The entities of the running game as a tree. What's in them is changed in <see cref="LivePropertiesPanel"/>.
/// </summary>
public sealed record LiveTreePanel(LiveView Live) : UiView
{
    /// <summary>The id of the row for the entity with this id.</summary>
    public static string RowId(string id) => "live:" + id;

    /// <summary>The id of the arrow that shows and hides the entity's children.</summary>
    public static string ArrowId(string id) => "live-fold:" + id;

    protected override UiView Build()
    {
        var rows = Use(() => Live.Rows);
        bool told = Use(() => Live.Game.World.Tick is not null);
        int reveals = Use(() => Live.Reveals);
        var content = rows.Count == 0
            ? EditorLook.Note(told ? "The game has no entities." : "Waiting for the game's entities…", 13f).Padding(12f).Id("live-note")
            : EditorLook.Rows(rows, row => new LiveRowView(Live, row), row => row.Id == Live.Revealed, reveals).Stretched();
        return EditorLook.Panel(content, Environment.Theme.Colors).Id("live-tree");
    }
}

/// <summary>How many entities the running game has, at the end of the line with the tab.</summary>
internal sealed record LiveCount(LiveView Live) : UiView
{
    protected override UiView Build()
    {
        int entities = Use(() => Live.Game.World.Entities.Count);
        bool told = Use(() => Live.Game.World.Tick is not null);
        return told
            ? EditorLook.Note(entities.ToString()).LineLimit(1).Padding(0f, 6f, 0f, 0f).Tooltip(EditorLook.Tip($"{entities} entities", Environment.Theme.Colors)).Id("live-count")
            : new Spacer().Frame(0f, 0f);
    }
}

/// <summary>One entity's row in the running game's tree.</summary>
internal sealed record LiveRowView(LiveView Live, LiveRow Row) : UiView
{
    protected override UiView Build()
    {
        bool selected = Use(() => Live.Selected == Row.Id);
        var colors = Environment.Theme.Colors;
        var name = new Text(Row.Name).FontSize(13f).Foreground(EditorLook.RowInk(selected, colors)).LineLimit(1);
        var arrow = Row.HasChildren
            ? TreeRow.Arrow(Row.Name, Row.Open, selected, () => Live.Toggle(Row.Id), colors).Id(LiveTreePanel.ArrowId(Row.Id))
            : null;
        return EditorLook.Clickable(look => TreeRow.Line(arrow, Row.Kind, name, Row.Note, Row.Depth, selected, look.Hovered, colors), () => Live.Select(Row.Id))
            .Semantics(UiRole.Option, Row.Name, Row.Note, selected)
            .Id(LiveTreePanel.RowId(Row.Id));
    }
}

/// <summary>The components of the entity that's selected in the running game, as they are now, with fields that change them there.</summary>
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
        return PropertiesPanel.Framed(Content(selected, entity, place, refused), Environment.Theme.Colors);
    }

    private UiView Content(string? selected, LiveEntity? entity, LivePlace? place, string? refused)
    {
        if (entity is null)
        {
            return selected is null
                ? PropertiesPanel.Nothing()
                : EditorLook.Note($"{selected} is gone from the game.").Padding(PropertiesPanel.Inset).Id("live-gone");
        }

        UiView?[] notes =
        [
            EditorLook.Note(entity.Path is null ? $"{entity.Id}, made by the game" : $"{entity.Id}, from the scene {entity.Scene}").LineLimit(2).Id("live-origin"),
            entity.Path is { } path && path != entity.Name ? EditorLook.Note(path).LineLimit(2) : null,
            place is null ? null : EditorLook.Note(place.Note).LineLimit(6).Id("live-place"),
            EditorLook.Note(entity.Path is null ? "It's in no scene file, so what you change is only in the running game, and isn't saved."
                : place is { Saved: true } ? "Everything else you change here is only in the running game, and isn't saved."
                : "What you change here is only in the running game, and isn't saved.").LineLimit(3).Id("live-unsaved"),
            refused is null ? null : new Text($"The game refused the last change of a place: {refused}").FontSize(12f).Foreground(Environment.Theme.Colors.Warning).LineLimit(6).Id("live-refused"),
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
