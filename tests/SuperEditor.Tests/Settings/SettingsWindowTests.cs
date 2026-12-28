using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Settings;

namespace SuperEditor.Tests.Settings;

public sealed class SettingsWindowTests : IDisposable
{
    private const int LongPageRows = 40;

    private readonly HeadlessRun<SettingsHost> _run = SettingsHost.StartOpen();

    public void Dispose() => _run.Dispose();

    /// <summary>A page too long for the window: forty switches, each turning on something of the page's own.</summary>
    private static SettingsPage LongPage(string id, string title)
    {
        bool[] on = new bool[LongPageRows];
        var items = Enumerable.Range(0, LongPageRows).Select(i => new ToggleSetting(
            LongRow(id, i),
            $"{title} {i + 1}",
            "One of many.",
            [],
            _ => on[i],
            (_, value) => on[i] = value));
        return new SettingsPage(id, title, [new SettingsSection("Everything", [.. items])]);
    }

    private static string LongRow(string page, int index) => $"{page}.{index}";

    private static void Search(HeadlessRun<SettingsHost> run, string text)
    {
        run.Click("settings-search");
        run.Type(text);
    }

    private static UiRect Row(HeadlessRun<SettingsHost> run, string setting) => run.FrameOf(SettingsWindow.RowId(setting));

    private static bool Inside(UiRect outer, UiRect inner) =>
        inner.X >= outer.X && inner.Y >= outer.Y && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom;

    /// <summary>What the controls on the right are called, from top to bottom.</summary>
    private static string[] Controls(HeadlessRun<SettingsHost> run) =>
        [.. run.Elements.Where(element => element.IsControl).OrderBy(element => element.Frame.Y).Select(element => element.Label)];

    /// <summary>
    /// The text on the right, from top to bottom. The tabs on the left have the pages' titles too, and the button under
    /// the window its own.
    /// </summary>
    private static ShownText[] Content(HeadlessRun<SettingsHost> run)
    {
        var content = run.FrameOf("settings-content");
        return [.. run.ShownText.Where(shown => shown.Text != "Under" && Inside(content, shown.Frame)).OrderBy(shown => shown.Frame.Y)];
    }

    private static UiElement[] Tabs(HeadlessRun<SettingsHost> run) => [.. run.Elements.Where(element => element.Role == UiRole.Tab)];

    /// <summary>Checks that this page of the editor's own is the one that's picked, and that its settings show.</summary>
    private static void AssertShows(HeadlessRun<SettingsHost> run, string page)
    {
        Assert.Equal(SettingsWindow.TabId(page), Assert.Single(Tabs(run), tab => tab.Checked == true).Id);
        Assert.Equal(SettingsCatalog.Pages.Single(each => each.Id == page).Items.Select(setting => setting.Label), Controls(run));
    }

    [Fact]
    public void Closed_it_shows_nothing_and_leaves_the_mouse_to_what_is_under_it()
    {
        using var run = SettingsHost.Start();

        Assert.False(run.Has("settings-window"));
        Assert.False(run.Has("settings-scrim"));
        Assert.Equal(["Under"], run.ShownText.Select(shown => shown.Text));

        run.Click(SettingsHost.Under);
        Assert.Equal(1, run.Game.Clicks);
        Assert.Equal(0, run.Game.Presses);

        // Beside the button there's only the game, as there is under the editor's scene view.
        run.ClickAt(new Vector2(40f, 40f));
        Assert.Equal(1, run.Game.Presses);
    }

    [Fact]
    public void Shows_the_window_in_the_middle_with_the_tabs_left_of_the_content_and_the_search_field_above_them()
    {
        var window = _run.FrameOf("settings-window");
        Assert.Equal((SettingsWindow.Width, SettingsWindow.Height), (window.Width, window.Height));
        Assert.Equal(_run.ScreenSize / 2f, window.Middle);
        Assert.Equal(new UiRect(0f, 0f, _run.ScreenSize.X, _run.ScreenSize.Y), _run.FrameOf("settings-scrim"));

        var close = _run.FrameOf("settings-close");
        var search = _run.FrameOf("settings-search");
        var tabs = _run.FrameOf("settings-tabs");
        var content = _run.FrameOf("settings-content");
        Assert.All([close, search, tabs, content], part => Assert.True(Inside(window, part), $"{part} should be inside the window."));
        Assert.Equal(SettingsWindow.TabsWidth, tabs.Width);
        Assert.True(search.Bottom <= tabs.Y, "The search field should be above the tabs.");
        Assert.True(search.Right <= content.X && tabs.Right <= content.X, "The tabs should be left of the content.");
        Assert.True(close.Bottom <= search.Y && close.Bottom <= content.Y, "The header should be above the rest.");
        Assert.True(content.Right - close.Right < close.Width, "The close button should be at the trailing edge.");

        // Nothing has focus, so Escape is the editor's, to close the window with.
        Assert.DoesNotContain(_run.Elements, element => element.Focused);
        _run.Press(Key.Escape);
        Assert.Equal(1, _run.Game.Escapes);
    }

    [Fact]
    public void Has_a_tab_for_each_page_and_shows_the_one_that_is_picked()
    {
        var tabs = Tabs(_run);
        Assert.Equal(SettingsCatalog.Pages.Select(page => page.Title), tabs.Select(tab => tab.Label));
        Assert.Equal(tabs.OrderBy(tab => tab.Frame.Y), tabs);
        AssertShows(_run, "interface");

        _run.Click(SettingsWindow.TabId("camera"));

        AssertShows(_run, "camera");
        var camera = SettingsCatalog.Pages[1];
        string[] shown = [.. Content(_run).Select(text => text.Text)];
        Assert.Contains("Camera", shown);
        Assert.All(camera.Sections, section => Assert.Contains(section.Title, shown));
        Assert.All(camera.Items, setting => Assert.Contains(setting.Description, shown));
    }

    [Fact]
    public void Opens_on_the_page_it_was_left_on_with_an_empty_search_or_on_the_page_it_is_told()
    {
        // A tab ends a search too.
        var state = _run.Game.State;
        Search(_run, "shadow");
        _run.Click(SettingsWindow.TabId("camera"));
        Assert.Equal("", _run.Element("settings-search").Value);
        AssertShows(_run, "camera");
        Search(_run, "shadow");

        state.Toggle();
        _run.Ticks(2);
        Assert.False(_run.Has("settings-window"));

        state.Toggle();
        _run.Ticks(2);
        Assert.Equal("", _run.Element("settings-search").Value);
        AssertShows(_run, "camera");

        state.Show("scene-view");
        _run.Ticks(2);
        AssertShows(_run, "scene-view");

        // A page there isn't is no reason to show nothing.
        state.Show("gone");
        _run.Ticks(2);
        AssertShows(_run, "interface");
    }

    [Fact]
    public void Keeps_every_rows_text_and_control_apart_and_inside_the_row()
    {
        foreach (float scale in new[] { 1f, 2f })
        {
            foreach (var page in SettingsCatalog.Pages)
            {
                using var run = SettingsHost.StartOpen(page: page.Id);
                run.UiScale = scale;
                run.Ticks(3);
                var left = page.Items.ToList();
                Assert.NotEmpty(CheckShownRows(run, left));

                // On the small screen the rest is further down, a few rows at a time so none is passed over.
                for (int i = 0; i < 60 && left.Count > 0; i++)
                {
                    run.Wheel(run.FrameOf("settings-content").Middle, -2f);
                    CheckShownRows(run, left);
                }

                Assert.Empty(left);
            }
        }
    }

    /// <summary>Checks the rows of these settings that are wholly in sight, takes those off the list and returns them.</summary>
    private static List<Setting> CheckShownRows(HeadlessRun<SettingsHost> run, List<Setting> settings)
    {
        var content = run.FrameOf("settings-content");
        var shown = settings.Where(setting => Inside(content, Row(run, setting.Id))).ToList();
        foreach (var setting in shown)
        {
            var row = Row(run, setting.Id);
            var control = run.Control(setting.Label).Frame;
            var texts = Content(run).Where(text => Inside(row, text.Frame)).ToList();
            var label = texts.Single(text => text.Text == setting.Label).Frame;
            var description = texts.Single(text => text.Text == setting.Description).Frame;
            Assert.True(Inside(row, control), $"The control of {setting.Label} should be inside its row.");
            Assert.True(label.Bottom <= description.Y, $"The description of {setting.Label} should be under its label.");
            Assert.True(control.Bottom <= description.Y, $"The control of {setting.Label} shouldn't cover its description.");

            // A toggle's label is part of it.
            Assert.True(setting is ToggleSetting || label.Right <= control.X, $"The control of {setting.Label} should be right of its label.");
            settings.Remove(setting);
        }

        return shown;
    }

    [Fact]
    public void Scrolls_a_long_page_and_keeps_the_windows_size()
    {
        using var run = SettingsHost.StartOpen([LongPage("long", "Switch"), LongPage("other", "Lever")]);
        string first = LongRow("long", 0);
        string last = LongRow("long", LongPageRows - 1);
        var window = run.FrameOf("settings-window");
        var content = run.FrameOf("settings-content");
        var top = Row(run, first);
        Assert.Equal((SettingsWindow.Width, SettingsWindow.Height), (window.Width, window.Height));
        Assert.True(Inside(content, top));
        Assert.True(Row(run, last).Y >= content.Bottom, "The last row should be out of sight at first.");

        run.Wheel(content.Middle, -100f);

        Assert.True(Inside(content, Row(run, last)), "The wheel should bring the last row into sight.");
        Assert.True(Row(run, first).Bottom <= content.Y);
        Assert.Equal(window, run.FrameOf("settings-window"));
        Assert.Equal(content, run.FrameOf("settings-content"));

        // Another page starts at its own top, and so does this one when it's picked again.
        run.Click(SettingsWindow.TabId("other"));
        Assert.Equal(top, Row(run, LongRow("other", 0)));
        run.Click(SettingsWindow.TabId("long"));
        Assert.Equal(top, Row(run, first));
    }

    [Fact]
    public void Scrolls_the_tabs_when_there_are_more_than_fit()
    {
        SettingsPage[] pages = [.. Enumerable.Range(0, 30).Select(i => new SettingsPage($"page-{i}", $"Page {i}", []))];
        using var run = SettingsHost.StartOpen(pages);
        var tabs = run.FrameOf("settings-tabs");
        Assert.True(run.FrameOf(SettingsWindow.TabId("page-29")).Y >= tabs.Bottom);

        run.Wheel(tabs.Middle, -100f);

        Assert.True(Inside(tabs, run.FrameOf(SettingsWindow.TabId("page-29"))));
        run.Click(SettingsWindow.TabId("page-29"));
        Assert.Equal("page-29", run.Game.State.Page);
    }

    [Fact]
    public void Finds_settings_on_every_page_and_shows_them_under_their_pages_titles()
    {
        const string query = "rotat";
        Search(_run, query);

        var found = SettingsSearch.Find(SettingsCatalog.Pages, query);
        var settings = found.SelectMany(page => page).ToList();
        Assert.True(settings.Count < SettingsCatalog.All.Count(), "The search should leave something out, or it shows nothing here.");
        Assert.True(found.Count > 1, "The search should find settings on more than one page.");
        Assert.Equal(query, _run.Element("settings-search").Value);
        Assert.Equal(settings.Select(setting => setting.Label), Controls(_run));
        Assert.Contains(Content(_run), text => text.Text == $"{settings.Count} settings match “{query}”");

        // Each page's title is above the first of its settings and under the last of the page before.
        float above = _run.FrameOf("settings-found").Bottom;
        foreach (var page in found)
        {
            var title = Content(_run).Single(text => text.Text == page.Key.Title).Frame;
            Assert.True(title.Y >= above, $"{page.Key.Title} should come after what's found on the pages before it.");
            foreach (var setting in page)
            {
                var row = Row(_run, setting.Id);
                Assert.True(row.Y >= title.Bottom, $"{setting.Label} should be under {page.Key.Title}.");
                above = row.Bottom;
            }
        }

        Assert.All(Tabs(_run), tab => Assert.False(tab.Checked));

        // Escape empties the field and goes no further, so it doesn't close the window as well.
        _run.Press(Key.Escape);

        Assert.Equal("", _run.Game.State.Query);
        Assert.Equal(0, _run.Game.Escapes);
        AssertShows(_run, "interface");
    }

    [Fact]
    public void Dims_the_tabs_of_pages_with_nothing_found()
    {
        float Ink(string title) => _run.ShownText.First(text => text.Text == title && text.Frame.X < _run.FrameOf("settings-content").X).Color.A;
        Assert.Equal([1f, 1f, 1f], [Ink("Interface"), Ink("Camera"), Ink("Scene view")]);

        Search(_run, "sun shadows");

        Assert.Equal("1 setting matches “sun shadows”", Content(_run)[0].Text);
        Assert.True(Ink("Interface") < 0.6f);
        Assert.True(Ink("Camera") < 0.6f);
        Assert.Equal(1f, Ink("Scene view"));
    }

    [Fact]
    public void Empties_the_search_with_the_button_in_the_field()
    {
        Assert.False(_run.Has("settings-clear"));
        Search(_run, "shadow");
        var field = _run.FrameOf("settings-search");
        Assert.True(Inside(field, _run.FrameOf("settings-clear")));
        Assert.True(_run.ShownText.First(text => text.Text == "shadow").Frame.Right <= _run.FrameOf("settings-clear").X);

        _run.Click("settings-clear");

        Assert.Equal("", _run.Element("settings-search").Value);
        Assert.False(_run.Has("settings-clear"));
        AssertShows(_run, "interface");
    }

    [Fact]
    public void Scrolls_a_search_that_finds_a_lot_and_starts_each_one_at_its_top()
    {
        using var run = SettingsHost.StartOpen([LongPage("long", "Switch"), LongPage("other", "Lever")]);
        Search(run, "many");
        var content = run.FrameOf("settings-content");
        string last = LongRow("other", LongPageRows - 1);
        Assert.Equal(2 * LongPageRows, Controls(run).Length);
        Assert.True(Row(run, last).Y >= content.Bottom);

        run.Wheel(content.Middle, -200f);
        Assert.True(Inside(content, Row(run, last)), "The wheel should bring the last setting found into sight.");
        Assert.Equal(content, run.FrameOf("settings-content"));

        Search(run, " lever");
        Assert.Equal(LongPageRows, Controls(run).Length);
        Assert.True(Inside(content, Row(run, LongRow("other", 0))), "Another search should start at its top.");
    }

    [Fact]
    public void Says_so_when_a_search_finds_nothing()
    {
        Search(_run, "xyz");

        Assert.Empty(Controls(_run));
        Assert.Equal(["No settings match “xyz”."], Content(_run).Select(text => text.Text));
        Assert.True(Inside(_run.FrameOf("settings-content"), _run.FrameOf("settings-empty")));
    }

    [Fact]
    public void Changes_a_setting_with_a_slider_and_says_its_value()
    {
        using var run = SettingsHost.StartOpen(page: "camera");
        var store = run.Game.Store;
        var slider = run.Control("Field of view").Frame;
        Assert.Equal("50", run.Control("Field of view").Value);

        // Held and dragged, it changes on the way, and the row stays where it is.
        run.HoldAt(slider.Middle);
        Assert.Equal(60f, store.Values.FieldOfView);
        run.MoveTo(new Vector2(slider.Right + 300f, slider.Y));
        run.LetGo();

        Assert.Equal(100f, store.Values.FieldOfView);
        Assert.True(store.Revision >= 2);
        Assert.Equal("100", run.Control("Field of view").Value);
        Assert.Equal(slider, run.Control("Field of view").Frame);
        Assert.Contains(Content(run), text => text.Text == "100°");
        Assert.True(run.Game.State.Open, "Letting go beside the window should only let go of the slider.");
    }

    [Fact]
    public void Picks_a_quality_that_sets_what_a_frame_costs_and_says_Custom_when_the_settings_are_none_of_them()
    {
        using var run = SettingsHost.StartOpen(page: "scene-view");
        var store = run.Game.Store;
        run.Wheel(run.FrameOf("settings-content").Middle, -5f);
        Assert.True(Inside(run.FrameOf("settings-content"), run.Control("Quality").Frame));

        Assert.Equal("Best", run.Control("Quality").Value);
        Pick("Fast", ["Fast", "Balanced", "Best"]);
        AssertPicture(0.75f, sun: false, contact: false, occlusion: false, smooth: false);

        store.Change(settings => settings.SunShadows = true);
        run.Ticks(2);
        Assert.Equal("Custom", run.Control("Quality").Value);

        // Custom is what the settings are now, so picking it leaves them.
        Pick("Custom", ["Fast", "Balanced", "Best", "Custom"]);
        AssertPicture(0.75f, sun: true, contact: false, occlusion: false, smooth: false);

        Pick("Balanced", ["Fast", "Balanced", "Best", "Custom"]);
        AssertPicture(1f, sun: true, contact: false, occlusion: false, smooth: true);

        store.Reset(SettingsCatalog.All.Single(setting => setting.Id == "scene-view.quality"));
        run.Ticks(2);
        AssertPicture(1f, sun: true, contact: true, occlusion: true, smooth: true);
        Assert.Equal("Best", run.Control("Quality").Value);

        void Pick(string name, string[] offered)
        {
            run.ClickControl("Quality");
            var items = run.Elements.Where(element => element.Role == UiRole.MenuItem).ToList();
            Assert.Equal(offered, items.Select(item => item.Label));
            run.ClickAt(items.Single(item => item.Label == name).Frame.Middle);
            run.Ticks(2);
        }

        void AssertPicture(float scale, bool sun, bool contact, bool occlusion, bool smooth) => Assert.Equal(
            (scale, sun, contact, occlusion, smooth),
            (store.Values.RenderScale, store.Values.SunShadows, store.Values.ContactShadows, store.Values.AmbientOcclusion, store.Values.AntiAliasing));
    }

    [Fact]
    public void Changes_a_setting_with_a_choice()
    {
        var store = _run.Game.Store;
        Assert.Equal("100%", _run.Control("Interface scale").Value);

        _run.ClickControl("Interface scale");
        var items = _run.Elements.Where(element => element.Role == UiRole.MenuItem).ToList();
        Assert.Equal(["75%", "100%", "125%", "150%", "175%", "200%"], items.Select(item => item.Label));
        _run.ClickAt(items[3].Frame.Middle);

        Assert.Equal(1.5f, store.Values.InterfaceScale);
        Assert.Equal(1, store.Revision);
        Assert.Equal("150%", _run.Control("Interface scale").Value);
        Assert.True(_run.Game.State.Open);
    }

    [Fact]
    public void Changes_a_setting_among_what_a_search_found_and_puts_it_back_with_a_right_click()
    {
        var store = new SettingsStore(new(new EditorSettings { ZoomSpeed = 2.5f }));
        using var run = SettingsHost.StartOpen(store: store);
        Search(run, "contact");

        run.ClickControl("Contact shadows");

        Assert.False(store.Values.ContactShadows);
        Assert.Equal(1, store.Revision);
        Assert.False(run.Control("Contact shadows").Checked);
        Assert.Equal("contact", run.Game.State.Query);

        run.ClickControl("Contact shadows", MouseButton.Right);

        Assert.True(store.Values.ContactShadows);
        Assert.True(run.Control("Contact shadows").Checked);
        Assert.Equal(2.5f, store.Values.ZoomSpeed);
        Assert.Equal("contact", run.Game.State.Query);
    }

    [Theory]
    [InlineData("camera.field-of-view", "80", "50")]
    [InlineData("camera.invert-look", "True", "False")]
    [InlineData("interface.scale", "150%", "100%")]
    public void Puts_a_setting_back_as_it_started_with_a_right_click_on_its_control(string id, string changed, string started)
    {
        var store = new SettingsStore(new(new EditorSettings { FieldOfView = 80f, InvertLook = true, InterfaceScale = 1.5f }));
        var setting = SettingsCatalog.All.Single(setting => setting.Id == id);
        using var run = SettingsHost.StartOpen(store: store, page: id.Split('.')[0]);
        string? Shown() => run.Control(setting.Label).Value ?? run.Control(setting.Label).Checked.ToString();
        Assert.Equal(changed, Shown());

        run.ClickControl(setting.Label, MouseButton.Right);

        Assert.Equal(started, Shown());
        Assert.True(setting.IsDefault(store.Values));
        Assert.Equal(1, store.Revision);
        Assert.Equal(2, SettingsCatalog.All.Count(each => !each.IsDefault(store.Values)));
        Assert.True(run.Game.State.Open);
        Assert.DoesNotContain(run.Elements, element => element.Role == UiRole.MenuItem);
    }

    [Fact]
    public void Puts_a_setting_back_with_a_right_click_anywhere_on_its_row()
    {
        var store = new SettingsStore();
        using var run = SettingsHost.StartOpen(store: store, page: "scene-view");
        var row = Row(run, "scene-view.grid");
        var does = Content(run).Single(text => text.Text.StartsWith("Shows a grid")).Frame;

        // On what the setting does, and in the row's empty corner.
        foreach (var place in new[] { does.Middle, new Vector2(row.X + 3f, row.Y + 3f) })
        {
            store.Change(settings => settings.ShowGrid = false);
            run.Ticks(2);
            Assert.False(run.Control("Grid").Checked);

            run.ClickAt(place, MouseButton.Right);

            Assert.True(store.Values.ShowGrid);
            Assert.True(run.Control("Grid").Checked);
        }
    }

    [Fact]
    public void Changes_nothing_with_a_right_click_on_a_setting_that_is_as_it_started_or_beside_the_settings()
    {
        var store = new SettingsStore(new(new EditorSettings { SunShadows = false }));
        using var run = SettingsHost.StartOpen(store: store, page: "scene-view");

        // The grid is on, as it is to begin with.
        run.ClickControl("Grid", MouseButton.Right);
        Assert.True(store.Values.ShowGrid);

        // The page's title and a tab have no setting to put back.
        run.ClickAt(Content(run).First(text => text.Text == "Scene view").Frame.Middle, MouseButton.Right);
        run.ClickAt(run.FrameOf(SettingsWindow.TabId("camera")).Middle, MouseButton.Right);

        Assert.False(store.Values.SunShadows);
        Assert.Equal(0, store.Revision);
        AssertShows(run, "scene-view");
        Assert.True(run.Game.State.Open);
    }

    [Fact]
    public void Builds_a_row_again_only_after_a_change()
    {
        int reads = 0;
        var counted = new ToggleSetting("counted", "Counted", "Counts how often it's read.", [], settings => { reads++; return settings.ShowGrid; }, (settings, on) => settings.ShowGrid = on);
        using var run = SettingsHost.StartOpen([new SettingsPage("page", "Page", [new SettingsSection("Section", [counted])])]);
        int built = reads;

        run.Ticks(20);
        Assert.Equal(built, reads);

        run.Game.Store.Change(settings => settings.ShowGrid = false);
        run.Ticks(2);
        Assert.Equal(built + 1, reads);
        Assert.False(run.Control("Counted").Checked);
    }

    [Fact]
    public void Closes_with_its_button_and_with_a_click_beside_it_but_not_on_an_empty_part_of_it()
    {
        var state = _run.Game.State;
        var window = _run.FrameOf("settings-window");
        var tabs = _run.FrameOf("settings-tabs");
        var content = _run.FrameOf("settings-content");

        // Over the button under it, the header, the room under the tabs and under the settings, and the window's very edge.
        _run.Click(SettingsHost.Under);
        _run.ClickAt(new Vector2(window.X + window.Width / 2f, window.Y + 12f));
        _run.ClickAt(new Vector2(tabs.X + 40f, tabs.Bottom - 20f));
        _run.ClickAt(new Vector2(content.X + 40f, content.Bottom - 20f));
        _run.ClickAt(new Vector2(window.Right - 0.5f, window.Y + 200f));
        Assert.True(state.Open);
        Assert.Equal(0, _run.Game.Clicks);

        _run.Click("settings-close");
        Assert.False(state.Open);
        Assert.False(_run.Has("settings-window"));

        state.Show();
        _run.Ticks(2);
        _run.ClickAt(new Vector2(window.Right + 10f, window.Y + 200f));
        Assert.False(state.Open);
        Assert.Equal(0, _run.Game.Clicks);
        Assert.Equal(0, _run.Game.Presses);

        // Closed again, the button is within reach again.
        _run.Click(SettingsHost.Under);
        Assert.Equal(1, _run.Game.Clicks);
    }

    [Fact]
    public void Shrinks_to_fit_a_small_screen_and_still_scrolls()
    {
        using var run = SettingsHost.StartOpen(page: "camera");
        run.UiScale = 2f;
        run.Ticks(3);
        var screen = run.FrameOf("settings-scrim");
        var window = run.FrameOf("settings-window");
        var content = run.FrameOf("settings-content");
        Assert.Equal((640f, 360f), (screen.Width, screen.Height));
        Assert.Equal(new UiRect(16f, 16f, screen.Width - 32f, screen.Height - 32f), window);
        Assert.All(["settings-close", "settings-search", "settings-tabs", "settings-content"], id => Assert.True(Inside(window, run.FrameOf(id)), $"{id} should be inside the window."));

        const string last = "camera.fast-flight";
        Assert.True(Row(run, last).Y >= content.Bottom);
        run.Wheel(content.Middle, -40f);

        Assert.True(Inside(content, Row(run, last)));
        Assert.Equal(window, run.FrameOf("settings-window"));
    }
}
