using System.Globalization;
using Super;
using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Fonts;

namespace SuperEditor.Projects;

/// <summary>The projects window's own title bar: the title, and on Windows the window's buttons.</summary>
public sealed record ProjectsTitleBar(WindowFrame Window, Action Close) : UiView
{
    /// <summary>What's at a point, in interface units from the window's top left corner, as <see cref="TitleBar.PartAt"/> says it for the editor.</summary>
    public static TitleBarPart PartAt(float x, float y, float width) => y < 0f || y >= TitleBar.Height ? TitleBarPart.None : (width - x) switch
    {
        <= TitleBar.ButtonWidth => TitleBarPart.Close,
        <= 2f * TitleBar.ButtonWidth => TitleBarPart.Maximize,
        <= 3f * TitleBar.ButtonWidth => TitleBarPart.Minimize,
        _ => TitleBarPart.Handle,
    };

    protected override UiView Build() => new HStack(VerticalAlignment.Center, 0f)
    {
        EditorLook.Note("Super Editor").Padding(12f, 0f),
        new Spacer(),
        WindowFrame.IsSupported ? new WindowButtons(Window, Close) : null,
    }
    .Frame(height: TitleBar.Height, maxWidth: UiExtensions.Infinity)
    .Background(Environment.Theme.Colors.Surface)
    .Id("title-bar");
}

/// <summary>
/// What the projects window has under its title bar: a search field and the button that adds a project, the projects, and
/// the button that opens the selected one.
/// </summary>
/// <param name="Browse">Asks for a project's folder, or null on a system where the editor has no dialog for it.</param>
public sealed record ProjectsWindow(ProjectPicker Picker, ProjectClicks Clicks, Action? Browse) : UiView
{
    public const string SearchId = "projects-search";
    public const string AddId = "projects-add";
    public const string OpenId = "projects-open";
    public const string ProblemId = "projects-problem";
    public const string EmptyId = "projects-empty";

    private const float Inset = 20f;

    /// <summary>The id of a project's row.</summary>
    public static string RowId(string folder) => "project:" + folder;

    /// <summary>The id of the button that takes a project out of the list.</summary>
    public static string RemoveId(string folder) => "project-remove:" + folder;

    protected override UiView Build()
    {
        string query = Use(() => Picker.Query);
        string? problem = Use(() => Picker.Problem);
        var selected = Use(() => Picker.Selected);
        bool opening = Use(() => Picker.Opening);
        var theme = Environment.Theme;
        return new VStack(HorizontalAlignment.Leading, 14f)
        {
            new HStack(VerticalAlignment.Center, 10f)
            {
                new Text("Projects").AsTitle(20f),
                new Spacer(),
                new SearchBox("Search projects", query, Picker.Search, SearchId, "projects-clear", Height: 30f, HasKeyboard: true).Frame(width: 260f),
                Browse is null ? null : new Button("Add project…", Browse) { Style = ButtonStyle.Secondary, Icon = IconName.Plus }.Id(AddId),
            },
            Listed(),
            new HStack(VerticalAlignment.Center, 10f)
            {
                problem is null ? null : new Text(problem).FontSize(12f).Foreground(theme.Colors.Warning).Id(ProblemId),
                new Spacer(),
                new Button(opening ? "Opening…" : "Open", Picker.Open) { Disabled = opening || selected is null or { Missing: true } }.Id(OpenId),
            },
        }
        .Padding(Inset)
        .Stretched()
        .Background(theme.Colors.Background)
        .SmallControls(theme, height: 30f, fontSize: 13f);
    }

    private UiView Listed()
    {
        var shown = Use(() => Picker.Shown);
        if (shown.Count > 0)
        {
            return new ScrollView { new VStack(HorizontalAlignment.Leading, 2f) { shown.Select(project => new ProjectRow(Picker, Clicks, project).Id(project.Folder)) } }.Stretched();
        }

        string said = Use(() => Picker.Any) ? "No projects match."
            : Browse is null ? "No projects yet. Start the editor with a project's folder after its name, and it's listed here."
            : "No projects yet. Add the folder of a game made with Super.";
        return EditorLook.Note(said, 13f).Id(EmptyId).Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity, alignment: Alignment.Center);
    }
}

/// <summary>A project in the list: its name over its folder, when it was last opened, and what takes it out of the list.</summary>
public sealed record ProjectRow(ProjectPicker Picker, ProjectClicks Clicks, ListedProject Project) : UiView
{
    private const float Height = 54f;
    private const float RemoveSize = 28f;

    protected override UiView Build()
    {
        bool selected = Use(() => Picker.Selected == Project);
        var colors = Environment.Theme.Colors;
        var row = EditorLook.Clickable(
            look => new HStack(VerticalAlignment.Center, 12f)
            {
                FileLook.Glyph(FileKind.Folder, 22f),
                new VStack(HorizontalAlignment.Leading, 2f)
                {
                    new Text(Project.Name).FontSize(14f).Foreground(EditorLook.RowInk(selected, colors)).LineLimit(1),
                    EditorLook.Note(Project.Folder).LineLimit(1),
                },
                new Spacer(),
                Project.Missing
                    ? new Text("Folder not found").FontSize(12f).Foreground(colors.Warning).LineLimit(1).LayoutPriority(1f)
                    : EditorLook.Note(When(Project.Opened, DateTime.UtcNow, TimeZoneInfo.Local)).LineLimit(1).LayoutPriority(1f),
            }
            .Opacity(Project.Missing ? 0.7f : 1f)
            .Padding(0f, 12f + RemoveSize + 8f, 0f, 12f)
            .AsRow(Height, selected, look.Hovered, colors)
            .CornerRadius(6f),
            () => Clicks.Click(Project.Folder))
            .Semantics(UiRole.Option, Project.Name, Project.Folder, selected)
            .Id(ProjectsWindow.RowId(Project.Folder));

        // Over the row and not in it, so that a click on it doesn't pick the row.
        return row.Overlay(
            EditorLook.IconButton(IconName.Close, 12f, RemoveSize, RemoveSize, "Remove from the list", colors, () => Picker.Remove(Project.Folder))
                .Tooltip(EditorLook.Tip("Remove from the list. Its files stay.", colors))
                .Id(ProjectsWindow.RemoveId(Project.Folder))
                .Padding(0f, 10f, 0f, 0f),
            Alignment.Trailing);
    }

    /// <summary>When a project was last opened, as a person would say it.</summary>
    public static string When(DateTime? opened, DateTime now, TimeZoneInfo zone)
    {
        if (opened is not { } utc)
        {
            return "Not opened yet";
        }

        var at = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone);
        int days = (TimeZoneInfo.ConvertTimeFromUtc(now, zone).Date - at.Date).Days;
        return days switch
        {
            0 => "Today " + at.ToString("HH:mm", CultureInfo.InvariantCulture),
            1 => "Yesterday",
            _ => at.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
        };
    }
}
