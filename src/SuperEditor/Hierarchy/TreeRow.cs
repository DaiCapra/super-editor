using System.Numerics;
using Super;
using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Icons;

namespace SuperEditor.Hierarchy;

/// <summary>What a row looks like in a tree of entities, those of a scene or of the running game.</summary>
internal static class TreeRow
{
    private const float Indent = 14f;
    private const float ArrowWidth = 18f;
    private const float IconSize = 14f;
    private const float ChangedSize = 6f;

    /// <summary>An entity's name in its row.</summary>
    public static UiView Name(string name, Color ink) => new Text(name).FontSize(13f).Foreground(ink).LineLimit(1);

    /// <param name="arrow">The arrow that shows and hides the entity's children, or null for one that has none.</param>
    /// <param name="changed">The id of the dot that says something of it is changed here, or null when nothing is.</param>
    public static UiView Line(UiView? arrow, EntityKind kind, UiView name, string? note, int depth, bool selected, bool hovered, ThemeColors colors, string? changed = null)
    {
        var ink = Ink(selected, colors);
        return new HStack(VerticalAlignment.Center, 6f)
        {
            arrow ?? new VStack().Frame(width: ArrowWidth),
            KindIcon(kind, ink),
            name,
            changed is null ? null : new Canvas(draw => draw.Circle(new Vector2(ChangedSize / 2f), ChangedSize / 2f, colors.Primary)).Frame(ChangedSize, ChangedSize).Id(changed),
            note is null ? null : new Text(note).FontSize(12f).Foreground(colors.MutedForeground).LineLimit(1),
        }
        .Padding(0f, 8f, 0f, 6f + depth * Indent)
        .AsRow(HierarchyPanel.RowHeight, selected, hovered, colors);
    }

    public static UiView Arrow(string name, bool open, bool selected, Action toggle, ThemeColors colors) => EditorLook.Clickable(
        look => new Icon(open ? IconName.ChevronDown : IconName.ChevronRight)
            .FontSize(12f)
            .Foreground(look.Hovered ? colors.Foreground : Ink(selected, colors))
            .Frame(ArrowWidth, HierarchyPanel.RowHeight),
        toggle)
        .Semantics(UiRole.Disclosure, name, isChecked: open);

    private static Color Ink(bool selected, ThemeColors colors) => selected ? colors.Foreground : colors.MutedForeground;

    /// <summary>An icon that says what kind of thing the entity is.</summary>
    private static UiView KindIcon(EntityKind kind, Color ink) => kind switch
    {
        EntityKind.Model => EditorIcons.View(EditorIcon.Box, IconSize, ink),
        EntityKind.Place => EditorIcons.View(EditorIcon.Axes, IconSize, ink),
        EntityKind.Scene => EditorIcons.View(EditorIcon.Clapperboard, IconSize, ink),
        EntityKind.Prefab => EditorIcons.View(EditorIcon.Prefab, IconSize, FileLook.Ink(FileKind.Prefab)),
        _ => new Canvas(draw => draw.Circle(new Vector2(IconSize / 2f), 2f, ink)).Frame(IconSize, IconSize),
    };
}
