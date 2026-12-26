using System.Text.Json;
using Super.Ui;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;
using SuperEditor.Properties;

namespace SuperEditor.Live;

/// <summary>
/// The entities of the running game as a tree, along the left of the window where the hierarchy is while the scene
/// shows. They can be looked at and not changed.
/// </summary>
public sealed record LiveTreePanel(LiveView Live, SideTabs Tabs) : UiView
{
    /// <summary>The id of the row for the entity with this id.</summary>
    public static string RowId(string id) => "live:" + id;

    /// <summary>The id of the arrow that shows and hides the entity's children.</summary>
    public static string ArrowId(string id) => "live-fold:" + id;

    protected override UiView Build()
    {
        var rows = Use(() => Live.Rows);
        int entities = Use(() => Live.Game.World.Entities.Count);
        bool told = Use(() => Live.Game.World.Tick is not null);
        var header = new HStack(VerticalAlignment.Center, 8f)
        {
            Tabs,
            new Spacer(),
            told ? EditorLook.Note(entities.ToString()).LineLimit(1).Padding(0f, 6f, 0f, 0f).Tooltip(EditorLook.Tip($"{entities} entities", Environment.Theme.Colors)).Id("live-count") : null,
        }
        .AsHeader();
        var content = rows.Count == 0
            ? EditorLook.Note(told ? "The game has no entities." : "Waiting for the game's entities…", 13f).Padding(12f).Id("live-note")
            : EditorLook.Rows(rows, row => new LiveRowView(Live, row), _ => false, 0).Stretched();
        return EditorLook.Panel(EditorLayout.HierarchyWidth, header, content, Environment.Theme.Colors).Id("live-tree");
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

/// <summary>The components of the entity that's selected in the running game, as they are now.</summary>
public sealed record LivePropertiesPanel(LiveView Live) : UiView
{
    /// <summary>The id of a component's part of the panel.</summary>
    public static string ComponentId(string component) => "live-component:" + component;

    protected override UiView Build()
    {
        string? selected = Use(() => Live.Selected);
        var entity = Use(() => Live.Entity);
        Use(() => Live.Entity?.Revision);
        return PropertiesPanel.Framed(Content(selected, entity), Environment.Theme.Colors);
    }

    private UiView Content(string? selected, LiveEntity? entity)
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
        ];
        UiView?[] components = [.. entity.Components.Select(component => Component(component.Key, JsonFiles.Parse(component.Value)))];
        return PropertiesPanel.Parts(entity.Name, "live-name", notes, components).Id(entity.Id);
    }

    /// <summary>A component's name with a row for each thing in it, or with just its value when it's a single one.</summary>
    private VStack Component(string name, JsonElement value)
    {
        JsonProperty[] fields = value.ValueKind == JsonValueKind.Object ? [.. value.EnumerateObject()] : [];
        UiView[] rows = value.ValueKind != JsonValueKind.Object ? [FieldLook.Line(Shown(value))]
            : fields is [{ Name: "value" } only] ? [FieldLook.Line(name == LiveWorld.Parent ? Named(Shown(only.Value)) : Shown(only.Value))]
            : [.. fields.Select(field => PropertiesPanel.Row(field.Name, FieldLook.Line(Shown(field.Value))))];
        return new VStack(HorizontalAlignment.Leading, 6f) { EditorLook.Title(name).Id(ComponentId(name)), rows };
    }

    /// <summary>An entity by its name, with its id after that.</summary>
    private string Named(string id) => Live.Game.World.Entities.TryGetValue(id, out var entity) ? $"{entity.Name} {id}" : id;

    /// <summary>A value for a person to read, so a text has no quotes.</summary>
    private static string Shown(JsonElement value) => JsonValues.TextOf(value) ?? JsonValues.Spaced(value);
}
