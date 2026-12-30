using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Icons;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// The scenes that are open, as a tab each over the scene view. A click shows one, and the cross beside its name closes it.
/// After the last one, no scene is open.
/// </summary>
/// <param name="ShowScene">Has the window show the open scene, in place of the running game.</param>
public sealed record SceneTabs(SceneSession Session, Action ShowScene) : UiView
{
    /// <summary>How tall the tabs are with the line under them.</summary>
    public const float Height = 30f;

    /// <summary>The id of all the tabs together.</summary>
    public const string StripId = "scene-tabs";

    /// <summary>The id of a scene's tab.</summary>
    public static string TabId(string scene) => "scene-tab:" + scene;

    /// <summary>The id of the cross that closes a scene's tab.</summary>
    public static string CloseId(string scene) => "scene-close:" + scene;

    /// <summary>What the tabs leave for the scene view in the inside of its panel, which is all of it while no scene is open.</summary>
    public static UiRect Under(UiRect inside, SceneSession session)
    {
        float height = session.Tabs.Count == 0 ? 0f : MathF.Min(Height, inside.Height);
        return inside with { Y = inside.Y + height, Height = inside.Height - height };
    }

    /// <summary>What a tab says: the last part of the scene's name, or all of it when another open scene ends the same.</summary>
    internal static string TitleOf(string scene, IReadOnlyList<string> tabs)
    {
        string plain = SceneNames.Plain(scene);
        string last = ScenePath.NameOf(plain);
        return tabs.Count(tab => ScenePath.NameOf(SceneNames.Plain(tab)) == last) > 1 ? plain : last;
    }

    protected override UiView Build()
    {
        var tabs = Use(() => Session.Tabs);
        string? shown = Use(() => Session.Name);
        var colors = Environment.Theme.Colors;
        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            new ScrollView(Axis.Horizontal) { tabs.Select(scene => Tab(scene, scene == shown, tabs, colors)) }
                .Frame(height: Height - EditorLayout.Line, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
            new Divider(),
        }
        .Background(colors.Surface)
        .Id(StripId);
    }

    private UiView Tab(string scene, bool shown, IReadOnlyList<string> tabs, ThemeColors colors)
    {
        var title = EditorLook.Clickable(
            look => new HStack(VerticalAlignment.Center, 5f)
            {
                SceneNames.IsPrefab(scene) ? EditorIcons.View(EditorIcon.Prefab, 12f, FileLook.Ink(FileKind.Prefab)) : null,
                new Text(TitleOf(scene, tabs)).FontSize(12f)
                    .Foreground(shown || look.Hovered ? colors.Foreground : colors.MutedForeground)
                    .LineLimit(1),
            }
                .Padding(0f, 4f, 0f, 12f)
                .Frame(height: Height - EditorLayout.Line),
            () =>
            {
                Session.Open(scene);
                ShowScene();
            })
            .Semantics(UiRole.Tab, scene, isChecked: shown)
            .Tooltip(EditorLook.Tip(scene, colors))
            .ContextMenu(
            [
                new MenuItem("Close", () => Session.Close(scene)),
                new MenuItem("Close others", () => CloseOthers(scene)) { Disabled = tabs.Count == 1 },
            ])
            .Id(TabId(scene));
        return new HStack(VerticalAlignment.Center, 0f)
        {
            title,
            EditorLook.IconButton(IconName.Close, 10f, 22f, 22f, $"Close {scene}", colors, () => Session.Close(scene)).Id(CloseId(scene)),
        }
        .Background(shown ? colors.Muted : default)
        .Overlay(new Rectangle().Fill(shown ? colors.Primary : default).Frame(height: 2f), Alignment.Top)
        .Id((scene, "tab"));
    }

    private void CloseOthers(string scene)
    {
        Session.Open(scene);
        foreach (string other in Session.Tabs.Where(tab => tab != scene))
        {
            Session.Close(other);
        }
    }
}
