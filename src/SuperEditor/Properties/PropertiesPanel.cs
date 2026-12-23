using System.Text.Json;
using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Hierarchy;
using SuperEditor.Scenes;

namespace SuperEditor.Properties;

/// <summary>
/// The properties of the selected entity, along the right of the window: what it's called, its transform as numbers to
/// type, and its other components as the file has them. It changes nothing itself. Each edit is one command, as
/// <see cref="TransformEdits"/> says.
/// </summary>
/// <param name="Names">What's typed in the hierarchy, as the keyboard is that's then.</param>
public sealed record PropertiesPanel(SceneSession Session, ICommandRunner Commands, HierarchyEdits Names) : UiView
{
    private const float HeaderHeight = 36f;

    /// <summary>The room between the panel's edges and what's in it, the same as before the header's title.</summary>
    internal const float Inset = 12f;

    protected override UiView Build()
    {
        // The numbers are other numbers after the files are read again, and a refusal goes once a command has worked.
        Use(() => Session.Revision);
        Use(() => Commands.Revision);
        string? selected = Use(() => Session.Selected);
        bool naming = Use(() => Names.Renaming is not null);
        var edits = UseState(new TransformEdits(Session, Commands)).Value;
        edits.Follow(leave: naming);

        return Framed(Content(selected, naming, edits), Environment.Theme.Colors);
    }

    /// <summary>The panel with its header and this under it, whatever the properties are of.</summary>
    internal static UiView Framed(UiView? content, ThemeColors colors) => new VStack(HorizontalAlignment.Leading, 0f)
    {
        EditorLook.Title("Properties").Padding(0f, 6f, 0f, Inset).Frame(height: HeaderHeight, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
        new Divider(),
        content,
    }
    .Frame(width: EditorLayout.PropertiesWidth, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
    .Background(colors.Surface)
    .Id("properties");

    private UiView? Content(string? selected, bool naming, TransformEdits edits)
    {
        if (Session.Scene is not { } scene)
        {
            return null;
        }

        if (selected is null || scene.Find(selected) is not { } entity)
        {
            return Note("Nothing is selected.").Padding(Inset).Id("properties-note");
        }

        var content = new VStack(HorizontalAlignment.Leading, 0f)
        {
            Part(Heading(entity)),
            new Divider(),
            Part(Transform(entity, edits)),
        };
        var others = entity.Components.Where(component => component.Key != SceneTransform.Component).ToArray();
        if (others.Length > 0)
        {
            content.Add(new Divider());
            content.Add(Part(Others(others)));
        }

        // Another entity's fields are other fields, with nothing left in them of what was typed for this one. They're
        // other ones while a name is typed in the hierarchy too, as only then the keyboard goes from them to that.
        return new ScrollView { content }
            .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
            .Id((entity.Path, naming));
    }

    /// <summary>One part of the panel, as wide as the panel is and with room round it.</summary>
    internal static UiView Part(UiView part) =>
        part.Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading).Padding(Inset);

    /// <summary>What the entity is called, where it is in the scene when it's under another, and the scene it places.</summary>
    private static UiView Heading(SceneEntity entity)
    {
        var heading = new VStack(HorizontalAlignment.Leading, 3f)
        {
            new Text(entity.Name).FontSize(15f).Weight(FontWeight.SemiBold).LineLimit(2).Id("entity-name"),
        };
        if (entity.Path != entity.Name)
        {
            heading.Add(Note(entity.Path).LineLimit(2).Id("entity-path"));
        }

        if (entity.PlacedScene is { } placed)
        {
            heading.Add(Note($"Places the scene {placed}.").LineLimit(2).Id("placed-scene"));
        }

        return heading;
    }

    /// <summary>The transform's rows, or a button that adds one, and under either what a command refused to do.</summary>
    private UiView Transform(SceneEntity entity, TransformEdits edits)
    {
        var section = Section("Transform");
        if (SceneTransform.Values(entity) is { } values)
        {
            section.Add(new TransformForm(edits, values));
        }
        else
        {
            section.Add(Note("This entity has no transform."));
            section.Add(new Button("Add transform", edits.AddTransform) { Style = ButtonStyle.Secondary }
                .ControlSize(ControlSize.Small)
                .Id("add-transform"));
        }

        if (edits.Refused is { } refused)
        {
            section.Add(new Text(refused).FontSize(12f).Foreground(Environment.Theme.Colors.Destructive).Id("properties-refused"));
        }

        return section;
    }

    private static UiView Others(IReadOnlyList<KeyValuePair<string, JsonElement>> components)
    {
        var section = Section("Other components");
        foreach (var (name, value) in components)
        {
            section.Add(new ComponentRow(name, value).Id("component:" + name));
        }

        return section;
    }

    private static VStack Section(string title) => new(HorizontalAlignment.Leading, 8f)
    {
        EditorLook.Title(title),
    };

    internal static UiView Note(string text) => new Text(text).FontSize(12f).Foreground(Tone.Muted);
}

/// <summary>A component the panel has no fields for: its name, and its value as the file has it, on one line.</summary>
internal sealed record ComponentRow(string Name, JsonElement Value) : UiView
{
    /// <summary>The room for the name, so the values of several components start at the same place.</summary>
    private const float NameWidth = 88f;

    /// <summary>How much of a value is laid out. No more than this fits on the line, and a value can be a whole level.</summary>
    private const int LongestValue = 100;

    protected override UiView Build()
    {
        string value = JsonValues.OneLine(Value);
        return new HStack(VerticalAlignment.Center, 8f)
        {
            new Text(Name).FontSize(13f).LineLimit(1).Frame(minWidth: NameWidth, alignment: Alignment.Leading).LayoutPriority(1f),
            new Text(value.Length > LongestValue ? value[..LongestValue] : value).FontSize(12f).Foreground(Tone.Muted).LineLimit(1),
        }
        .Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading);
    }
}
