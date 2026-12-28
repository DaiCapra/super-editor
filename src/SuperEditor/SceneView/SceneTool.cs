using Super;
using Super.Ui;
using SuperEditor.Hierarchy;
using SuperEditor.Icons;
using SuperEditor.Keyboard;
using SuperEditor.Settings;

namespace SuperEditor.SceneView;

/// <summary>
/// What a tool on the scene view's toolbar has to work with: the open scene, the settings, what changes the scene,
/// how the view draws and what it's of, which can be the running game.
/// </summary>
public sealed record SceneToolContext(SceneSession Session, SettingsStore Settings, HierarchyEdits Edits, SceneDrawing Drawing, SceneSources Sources);

/// <summary>
/// One thing on the scene view's toolbar. <see cref="SceneTools"/> lists them, and the toolbar shows whatever is
/// there, so a new tool is an entry in that list. One that's neither a button nor a menu is a kind of its own with a
/// view of its own.
/// </summary>
/// <param name="Id">A name for it that never changes, such as <c>grid</c>.</param>
public abstract record SceneTool(string Id)
{
    /// <summary>The id its view has in the window.</summary>
    public string ViewId => "scene-tool:" + Id;

    /// <summary>What shows on the toolbar. It reads what it shows from the context, so it follows that by itself.</summary>
    public abstract UiView View(SceneToolContext context);
}

/// <summary>A tool that's an icon to click: it does something, or switches something on and off.</summary>
/// <param name="Label">What it's called, for whoever can't see the icon.</param>
/// <param name="Tip">What it does, which shows when it's pointed at.</param>
public sealed record SceneToolButton(
    string Id,
    string Label,
    string Tip,
    EditorIcon Icon,
    Action<SceneToolContext> Click) : SceneTool(Id)
{
    /// <summary>An icon that shows faintly behind its own, if any.</summary>
    public EditorIcon? Fill { get; init; }

    /// <summary>Whether what it switches is on now. Without this it never is, as for one that only does something.</summary>
    public Func<SceneToolContext, bool> IsOn { get; init; } = _ => false;

    /// <summary>Whether it can't be clicked now. Without this it always can.</summary>
    public Func<SceneToolContext, bool> IsDisabled { get; init; } = _ => false;

    /// <summary>The shortcut that does the same, whose keys show with the tip, or null for none.</summary>
    public Shortcut? Shortcut { get; init; }

    public override UiView View(SceneToolContext context) => new SceneToolButtonView(this, context);
}

/// <summary>A tool that's a value to pick from a short list, which shows the one that's picked.</summary>
/// <param name="Tip">What the value is for, which shows when it's pointed at.</param>
/// <param name="Picked">The value as it stands, as the toolbar writes it.</param>
/// <param name="Items">What there is to pick from.</param>
public sealed record SceneToolMenu(
    string Id,
    string Tip,
    Func<SceneToolContext, string> Picked,
    Func<SceneToolContext, IReadOnlyList<MenuItem>> Items) : SceneTool(Id)
{
    /// <summary>Something else that the items go by than what's picked, so that they're made again when it changes.</summary>
    public Func<SceneToolContext, object> Follows { get; init; } = _ => false;

    public override UiView View(SceneToolContext context) => new SceneToolMenuView(this, context);
}

/// <summary>A button of the toolbar, which is built again only when it goes on or off, or when whether it can be clicked changes.</summary>
internal sealed record SceneToolButtonView(SceneToolButton Tool, SceneToolContext Context) : UiView
{
    protected override UiView Build()
    {
        bool on = Use(() => Tool.IsOn(Context));
        bool disabled = Use(() => Tool.IsDisabled(Context));
        string? keys = Use(() => Tool.Shortcut?.In(Context.Settings.Values))?.ToString();
        var colors = Environment.Theme.Colors;
        return EditorLook.Clickable(look =>
        {
            var ink = disabled ? colors.MutedForeground with { A = 0.35f }
                : on || look.Hovered ? colors.Foreground
                : colors.MutedForeground;
            var back = on ? EditorLook.Accent : look.Hovered && !disabled ? colors.Hover : default;
            return EditorIcons.View(Tool.Icon, SceneToolbar.IconSize, ink, Tool.Fill)
                .Frame(SceneToolbar.ButtonSize, SceneToolbar.ButtonSize)
                .Background(back)
                .CornerRadius(4f);
        }, () => Tool.Click(Context))
        .Semantics(UiRole.Button, Tool.Label, isChecked: on)
        .Disabled(disabled)
        .Tooltip(EditorLook.Tip(Tool.Tip, colors, keys: keys))
        .Id(Tool.ViewId);
    }
}

/// <summary>A menu of the toolbar, which is built again only when another value is picked or what else its items go by changes.</summary>
internal sealed record SceneToolMenuView(SceneToolMenu Tool, SceneToolContext Context) : UiView
{
    protected override UiView Build()
    {
        string picked = Use(() => Tool.Picked(Context));
        Use(() => Tool.Follows(Context));
        var colors = Environment.Theme.Colors;
        return new Menu(picked, Tool.Items(Context))
            .Id(Tool.ViewId)
            .Tooltip(EditorLook.Tip(Tool.Tip, colors))
            .SmallControls(Environment.Theme, SceneToolbar.ButtonSize, 12f);
    }
}
