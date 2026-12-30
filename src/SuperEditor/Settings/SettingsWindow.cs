using Super.Ui;
using SuperEditor.Fonts;

namespace SuperEditor.Settings;

/// <summary>
/// The settings window: a search field over a tab for each page on the left, and the picked page's settings on the
/// right. With something in the search field, the right side shows what it finds on every page instead, and the
/// settings can be changed there just the same.
/// </summary>
public sealed record SettingsWindow(SettingsStore Store, SettingsWindowState State, IReadOnlyList<SettingsPage> Pages) : UiView
{
    /// <summary>How wide the window is when there's room for it.</summary>
    public const float Width = 860f;

    /// <summary>How tall the window is when there's room for it. A longer page scrolls.</summary>
    public const float Height = 580f;

    public const float TabsWidth = 200f;

    private const float HeaderHeight = 40f;

    /// <summary>How thick the line round the window is.</summary>
    private const float Line = 1f;

    /// <summary>The id of the tab for a page.</summary>
    public static string TabId(string page) => "settings-tab:" + page;

    /// <summary>The id of the row for a setting, on its page and among what a search finds.</summary>
    public static string RowId(string setting) => "setting:" + setting;

    /// <summary>The id of what shows a shortcut's keys and is clicked to change them.</summary>
    public static string KeysId(string shortcut) => "keys:" + shortcut;

    /// <summary>The id of the button that takes a shortcut's keys away, which shows while new ones are waited for.</summary>
    public static string NoKeysId(string shortcut) => "no-keys:" + shortcut;

    /// <summary>The id of the line that says what else a shortcut's keys do, or why the ones pressed can't be used.</summary>
    public static string KeysNoteId(string shortcut) => "keys-note:" + shortcut;

    protected override UiView Build()
    {
        string query = Use(() => State.Query);
        string? picked = Use(() => State.Page);
        var theme = Environment.Theme;

        string search = query.Trim();
        var found = SettingsSearch.Find(Pages, search);

        // While searching, what shows is from every page, so none of them is the picked one.
        var page = search.Length > 0 ? null : Pages.FirstOrDefault(page => page.Id == picked) ?? Pages.FirstOrDefault();

        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            Header(),
            new Divider(),
            new HStack(VerticalAlignment.Top, 0f)
            {
                Sidebar(query, page, found),
                new Divider(),
                page is null
                    ? Scrolled("search:" + search, Said(search, found), found.Select(on => new SettingsSection(on.Key.Title, [.. on])))
                    : Scrolled("page:" + page.Id, new Text(page.Title).AsTitle(17f), page.Sections),
            }
            .Stretched(),
        }
        .Stretched()
        .Padding(Line)
        .Background(theme.Colors.Raised)
        .Border(Line, theme.Colors.Border)
        .CornerRadius(theme.RadiusLarge)
        .Shadow(theme.Shadows.Large)
        .Id("settings-window")
        .Frame(maxWidth: Width, maxHeight: Height)
        .SmallControls(theme, height: 26f, fontSize: 13f);
    }

    private UiView Header() => new HStack(VerticalAlignment.Center, 8f)
    {
        new Text("Settings").AsTitle(13f),
        new Spacer(),
        new Button("", State.Close) { Style = ButtonStyle.Ghost, Icon = IconName.Close }.Id("settings-close"),
    }
    .Padding(0f, 7f, 0f, 16f)
    .Frame(height: HeaderHeight, maxWidth: UiExtensions.Infinity);

    /// <summary>
    /// The search field and the tabs, which scroll so any number of pages fits. While searching, the pages with
    /// nothing found are dimmed, so the tabs say where the settings found are.
    /// </summary>
    private UiView Sidebar(string query, SettingsPage? picked, ILookup<SettingsPage, Setting> found) => new VStack(HorizontalAlignment.Leading, 0f)
    {
        new SearchBox("Search settings", query, State.Search, "settings-search", "settings-clear").Padding(12f, 12f, 8f, 12f),
        new ScrollView
        {
            from page in Pages
            let dimmed = picked is null && !found.Contains(page)
            select new SettingsWindowTab(State, page, page == picked, dimmed).Id(TabId(page.Id)),
        }
        .Stretched()
        .Id("settings-tabs"),
    }
    .Frame(width: TabsWidth, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
    .Background(Environment.Theme.Colors.Surface)
    .CornerRadius(new CornerRadii(0f, 0f, 0f, InnerRadius));

    /// <summary>How many settings a search found, or that it found nothing.</summary>
    private static UiView Said(string query, ILookup<SettingsPage, Setting> found)
    {
        string said = found.Sum(page => page.Count()) switch
        {
            0 => $"No settings match “{query}”.",
            1 => $"1 setting matches “{query}”",
            int count => $"{count} settings match “{query}”",
        };

        // A search can be any length, so it's cut before it pushes the settings away.
        return EditorLook.Note(said, 13f).LineLimit(2).Id(found.Count == 0 ? "settings-empty" : "settings-found");
    }

    /// <summary>
    /// The right side: a heading over groups of settings, each on a panel of its own. Naming the scroll view after what
    /// it shows makes it a new one for each page and each search, so each starts at its top.
    /// </summary>
    private UiView Scrolled(string shows, UiView heading, IEnumerable<SettingsSection> groups) => new ScrollView
    {
        new VStack(HorizontalAlignment.Leading, 18f) { heading, groups.Select(group => new SettingsWindowGroup(Store, State, group)) }
            .Padding(16f, 20f, 20f, 20f)
            .Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.TopLeading),
    }
    .Id(shows)
    .Stretched()
    .CornerRadius(new CornerRadii(0f, 0f, InnerRadius, 0f))
    .Id("settings-content");

    /// <summary>
    /// How round the window's corners are inside its line. Each side rounds only the corner it has. A scroll view cuts
    /// off what's in it with the corners of what it's in, and would otherwise have all four of the window's.
    /// </summary>
    private static float InnerRadius => Environment.Theme.RadiusLarge - Line;
}
