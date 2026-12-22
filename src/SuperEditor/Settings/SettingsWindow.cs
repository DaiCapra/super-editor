using Super.Ui;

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

    protected override UiView Build()
    {
        string query = Use(() => State.Query);
        string? picked = Use(() => State.Page);
        var theme = Environment.Theme;

        string search = query.Trim();
        var matches = SettingsSearch.Find(Pages, search);

        // While searching, what shows is from every page, so none of them is the picked one.
        var page = search.Length > 0 ? null : Pages.FirstOrDefault(page => page.Id == picked) ?? Pages.FirstOrDefault();

        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            Header(),
            new Divider(),
            new HStack(VerticalAlignment.Top, 0f)
            {
                Sidebar(query, page, matches),
                new Divider(),
                page is null
                    ? Scrolled("search:" + search, new SettingsWindowResults(Store, search, matches))
                    : Scrolled("page:" + page.Id, new SettingsWindowPage(Store, page)),
            }
            .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading),
        }
        .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
        .Padding(Line)
        .Background(theme.Colors.Raised)
        .Border(Line, theme.Colors.Border)
        .CornerRadius(theme.RadiusLarge)
        .Shadow(theme.Shadows.Large)
        .Id("settings-window")
        .Frame(maxWidth: Width, maxHeight: Height)
        .ControlSize(ControlSize.Small)
        .Theme(theme with { Small = theme.Small with { Height = 26f, FontSize = 13f } });
    }

    private UiView Header() => new HStack(VerticalAlignment.Center, 8f)
    {
        new Text("Settings").FontSize(13f).Weight(FontWeight.SemiBold),
        new Spacer(),
        new Button("", State.Close) { Style = ButtonStyle.Ghost, Icon = IconName.Close }.Id("settings-close"),
    }
    .Padding(0f, 7f, 0f, 16f)
    .Frame(height: HeaderHeight, maxWidth: UiExtensions.Infinity);

    /// <summary>
    /// The search field and the tabs, which scroll so any number of pages fits. While searching, the pages with
    /// nothing found are dimmed, so the tabs say where the settings found are.
    /// </summary>
    private UiView Sidebar(string query, SettingsPage? picked, IReadOnlyList<SettingsMatch> matches)
    {
        var tabs = new VStack(HorizontalAlignment.Leading, 0f);
        foreach (var page in Pages)
        {
            bool dimmed = picked is null && matches.All(match => match.Page.Id != page.Id);
            tabs.Add(new SettingsWindowTab(State, page, page == picked, dimmed).Id(TabId(page.Id)));
        }

        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            new SettingsWindowSearch(State, query).Padding(12f, 12f, 8f, 12f),
            new ScrollView { tabs }
                .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
                .Id("settings-tabs"),
        }
        .Frame(width: TabsWidth, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
        .Background(Environment.Theme.Colors.Surface)
        .CornerRadius(new CornerRadii(0f, 0f, 0f, InnerRadius));
    }

    /// <summary>
    /// The right side with <paramref name="column"/> in it. Naming the scroll view after what it shows makes it a new
    /// one for each page and each search, so each starts at its top.
    /// </summary>
    private static UiView Scrolled(string shows, UiView column) => new ScrollView
    {
        column
            .Padding(16f, 20f, 20f, 20f)
            .Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.TopLeading),
    }
    .Id(shows)
    .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.TopLeading)
    .CornerRadius(new CornerRadii(0f, 0f, InnerRadius, 0f))
    .Id("settings-content");

    /// <summary>
    /// How round the window's corners are inside its line. Each side rounds only the corner it has. A scroll view cuts
    /// off what's in it with the corners of what it's in, and would otherwise have all four of the window's.
    /// </summary>
    private static float InnerRadius => Environment.Theme.RadiusLarge - Line;
}
