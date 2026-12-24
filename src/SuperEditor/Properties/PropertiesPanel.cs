using System.Text.Json;
using Super.Ui;
using SuperEditor.Files;
using SuperEditor.Forms;
using SuperEditor.Hierarchy;
using SuperEditor.Scenes;

namespace SuperEditor.Properties;

/// <summary>
/// The properties of the selected entity, along the right of the window: what it's called, its transform as numbers to
/// type, and its other components as the file has them. It changes nothing itself. Each edit is one command, as
/// <see cref="FieldEdits"/> says.
/// </summary>
/// <param name="Names">What's typed in the hierarchy, as the keyboard is that's then.</param>
public sealed record PropertiesPanel(SceneSession Session, FieldEdits Edits, HierarchyEdits Names) : UiView
{
    /// <summary>The room between the panel's edges and what's in it, the same as before the header's title.</summary>
    internal const float Inset = 12f;

    /// <summary>The room for a component's name, so the values of several start at the same place.</summary>
    private const float NameWidth = 88f;

    protected override UiView Build()
    {
        // The numbers are other numbers after the files are read again.
        Use(() => Session.Revision);
        string? selected = Use(() => Session.Selected);
        bool naming = Use(() => Names.Renaming is not null);
        return Framed(Content(selected, naming), Environment.Theme.Colors);
    }

    /// <summary>The panel with its header and this under it, whatever the properties are of.</summary>
    internal static UiView Framed(UiView? content, ThemeColors colors) =>
        EditorLook.Panel(EditorLayout.PropertiesWidth, EditorLook.Title("Properties").AsHeader(), content, colors).Id("properties");

    /// <summary>What stands in the panel while there's nothing to show the properties of.</summary>
    internal static UiView Nothing() => EditorLook.Note("Nothing is selected.").Padding(Inset);

    private UiView? Content(string? selected, bool naming)
    {
        if (Session.Scene is not { } scene)
        {
            return null;
        }

        if (selected is null || scene.Find(selected) is not { } entity)
        {
            return Nothing().Id("properties-note");
        }

        var others = entity.Components.Where(component => component.Key != SceneTransform.Component).ToArray();
        var content = new VStack(HorizontalAlignment.Leading, 0f)
        {
            Part(Heading(entity)),
            new Divider(),
            Part(Transform(entity)),
            others.Length > 0 ? new Divider() : null,
            others.Length > 0 ? Part(Others(others)) : null,
        };

        // Another entity's fields are other fields, with nothing left in them of what was typed for this one. They're
        // other ones while a name is typed in the hierarchy too, as only then the keyboard goes from them to that.
        return new ScrollView { content }.Stretched().Id((entity.Path, naming));
    }

    /// <summary>One part of the panel, as wide as the panel is and with room round it.</summary>
    internal static UiView Part(UiView part) =>
        part.Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading).Padding(Inset);

    /// <summary>What the entity is called, where it is in the scene when it's under another, and the scene it places.</summary>
    private static UiView Heading(SceneEntity entity) => new VStack(HorizontalAlignment.Leading, 3f)
    {
        new Text(entity.Name).FontSize(15f).Weight(FontWeight.SemiBold).LineLimit(2).Id("entity-name"),
        entity.Path == entity.Name ? null : EditorLook.Note(entity.Path).LineLimit(2).Id("entity-path"),
        entity.PlacedScene is { } placed ? EditorLook.Note($"Places the scene {placed}.").LineLimit(2).Id("placed-scene") : null,
    };

    /// <summary>The transform's rows, or a button that adds one, and under either what a command refused to do.</summary>
    private UiView Transform(SceneEntity entity)
    {
        var transform = TransformSubject.Field(entity);
        string? refused = Use(() => Edits.Refused(SceneTransform.Component));
        var add = new Button("Add transform", () => Edits.Set(transform, "{}")) { Style = ButtonStyle.Secondary };
        return new VStack(HorizontalAlignment.Leading, 8f)
        {
            EditorLook.Title("Transform"),
            transform.Set is { } values ? new FieldForm(Edits, transform.Schema, values, FormLook.Narrow, transform) : EditorLook.Note("This entity has no transform."),
            transform.Set is null ? add.ControlSize(ControlSize.Small).Id("add-transform") : null,

            // The rows say what was refused in them.
            FieldLook.Refused(refused, SceneTransform.Component, Environment.Theme.Colors),
        };
    }

    private static UiView Others(IEnumerable<KeyValuePair<string, JsonElement>> components) => new VStack(HorizontalAlignment.Leading, 8f)
    {
        EditorLook.Title("Other components"),
        components.Select(component => Row(component.Key, component.Value)),
    };

    /// <summary>A component the panel has no fields for: its name, and its value as the file has it, on one line.</summary>
    private static UiView Row(string name, JsonElement value) => new HStack(VerticalAlignment.Center, 8f)
    {
        new Text(name).FontSize(13f).LineLimit(1).Frame(minWidth: NameWidth, alignment: Alignment.Leading).LayoutPriority(1f),
        FieldLook.Line(JsonValues.OneLine(value)),
    }
    .Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)
    .Id("component:" + name);
}
