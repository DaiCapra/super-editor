using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Settings;

namespace SuperEditor.Tests.Settings;

public class SettingsWindowTests
{
    private const int LongPageRows = 40;

    /// <summary>A page too long for the window: forty switches, each turning on something of the page's own.</summary>
    private static SettingsPage LongPage(string id, string title)
    {
        bool[] on = new bool[LongPageRows];
        var items = Enumerable.Range(0, LongPageRows).Select(i => new ToggleSetting(
            LongRow(id, i),
            $"{title} {i + 1}",
            "One of many.",
            _ => on[i],
            (_, value) => on[i] = value));
        return new SettingsPage(id, title, [new SettingsSection("Everything", [.. items])]);
    }

    private static string LongRow(string page, int index) => $"{page}.{index}";

    private static Vector2 Middle(UiRect frame) => new(frame.X + frame.Width / 2f, frame.Y + frame.Height / 2f);

    /// <summary>Clicks a place given in interface units, which the mouse has to be told in pixels.</summary>
    private static void ClickAt(HeadlessRun<SettingsHost> run, Vector2 position)
    {
        run.Input.MoveMouse(position * run.UiScale);
        run.Ticks(1);
        run.Input.Press(MouseButton.Left);
        run.Ticks(3);
    }

    private static void Click(HeadlessRun<SettingsHost> run, string id) => ClickAt(run, Middle(run.FrameOf(id)));

    /// <summary>Clicks a place given in interface units with the right button.</summary>
    private static void RightClickAt(HeadlessRun<SettingsHost> run, Vector2 position)
    {
        run.Input.MoveMouse(position * run.UiScale);
        run.Ticks(1);
        run.Input.Press(MouseButton.Right);
        run.Ticks(3);
    }

    /// <summary>Turns the wheel this many notches towards the end of what's under this place.</summary>
    private static void WheelDown(HeadlessRun<SettingsHost> run, Vector2 position, float notches)
    {
        run.Input.MoveMouse(position * run.UiScale);
        run.Ticks(1);
        run.Input.Scroll(-notches);
        run.Ticks(3);
    }

    private static void Type(HeadlessRun<SettingsHost> run, string text)
    {
        Click(run, "settings-search");
        run.Input.Type(text);
        run.Ticks(3);
    }

    private static bool Has(HeadlessRun<SettingsHost> run, string id)
    {
        try
        {
            run.FrameOf(id);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static bool Inside(UiRect outer, UiRect inner) =>
        inner.X >= outer.X && inner.Y >= outer.Y && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom;

    /// <summary>The control for the setting with this label. There has to be exactly one.</summary>
    private static UiElement Control(HeadlessRun<SettingsHost> run, string label) =>
        run.Elements.Single(element => IsControl(element) && element.Label == label);

    /// <summary>What the controls on the right are called, from top to bottom.</summary>
    private static string[] Controls(HeadlessRun<SettingsHost> run) =>
        [.. run.Elements.Where(IsControl).OrderBy(element => element.Frame.Y).Select(element => element.Label)];

    private static bool IsControl(UiElement element) => element.Role is UiRole.Switch or UiRole.Slider or UiRole.Picker;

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

    [Fact]
    public void Closed_it_shows_nothing_and_leaves_the_mouse_to_what_is_under_it()
    {
        using var run = SettingsHost.Start();

        Assert.False(Has(run, "settings-window"));
        Assert.False(Has(run, "settings-scrim"));
        Assert.Equal(["Under"], run.ShownText.Select(shown => shown.Text));

        Click(run, SettingsHost.Under);
        Assert.Equal(1, run.Game.Clicks);
        Assert.Equal(0, run.Game.Presses);

        // Beside the button there's only the game, as there is under the editor's scene view.
        ClickAt(run, new Vector2(40f, 40f));
        Assert.Equal(1, run.Game.Presses);
        Assert.False(run.Game.OverUi);
        WheelDown(run, new Vector2(40f, 40f), 2f);
        Assert.Equal(-2f, run.Game.Turned);
    }

    [Fact]
    public void Open_it_keeps_the_mouse_and_the_wheel_from_what_is_under_it()
    {
        using var run = SettingsHost.StartOpen();

        // The button is under the window's middle, and the corner is under the scrim.
        Click(run, SettingsHost.Under);
        WheelDown(run, Middle(run.FrameOf("settings-window")), 2f);
        WheelDown(run, new Vector2(40f, 40f), 2f);
        Assert.True(run.Game.OverUi);
        Assert.True(run.Game.State.Open);
        ClickAt(run, new Vector2(40f, 40f));

        Assert.Equal(0, run.Game.Clicks);
        Assert.Equal(0, run.Game.Presses);
        Assert.Equal(0f, run.Game.Turned);

        // Closed again, the button is within reach again.
        Assert.False(run.Game.State.Open);
        Click(run, SettingsHost.Under);
        Assert.Equal(1, run.Game.Clicks);
    }

    [Fact]
    public void Shows_the_window_in_the_middle_with_the_tabs_left_of_the_content_and_the_search_field_above_them()
    {
        using var run = SettingsHost.StartOpen();

        var window = run.FrameOf("settings-window");
        Assert.Equal((SettingsWindow.Width, SettingsWindow.Height), (window.Width, window.Height));
        Assert.Equal(run.ScreenSize / 2f, Middle(window));
        Assert.Equal(new UiRect(0f, 0f, run.ScreenSize.X, run.ScreenSize.Y), run.FrameOf("settings-scrim"));

        var close = run.FrameOf("settings-close");
        var search = run.FrameOf("settings-search");
        var tabs = run.FrameOf("settings-tabs");
        var content = run.FrameOf("settings-content");
        Assert.All([close, search, tabs, content], part => Assert.True(Inside(window, part), $"{part} should be inside the window."));
        Assert.Equal(SettingsWindow.TabsWidth, tabs.Width);
        Assert.True(search.Bottom <= tabs.Y, "The search field should be above the tabs.");
        Assert.True(search.Right <= content.X && tabs.Right <= content.X, "The tabs should be left of the content.");
        Assert.True(close.Bottom <= search.Y && close.Bottom <= content.Y, "The header should be above the rest.");
        Assert.True(content.Right - close.Right < close.Width, "The close button should be at the trailing edge.");

        // Nothing has focus, so Escape is the editor's, to close the window with.
        Assert.DoesNotContain(run.Elements, element => element.Focused);
        run.Input.Press(Key.Escape);
        run.Ticks(2);
        Assert.Equal(1, run.Game.Escapes);
    }

    [Fact]
    public void Has_a_tab_for_each_page_and_shows_the_one_that_is_picked()
    {
        using var run = SettingsHost.StartOpen();

        var tabs = Tabs(run);
        Assert.Equal(SettingsCatalog.Pages.Select(page => page.Title), tabs.Select(tab => tab.Label));
        Assert.Equal(tabs.OrderBy(tab => tab.Frame.Y), tabs);
        Assert.Equal([true, false, false], tabs.Select(tab => tab.Checked));
        Assert.Equal(SettingsCatalog.Pages[0].Items.Select(setting => setting.Label), Controls(run));

        Click(run, SettingsWindow.TabId("camera"));

        Assert.Equal([false, true, false], Tabs(run).Select(tab => tab.Checked));
        var camera = SettingsCatalog.Pages[1];
        Assert.Equal(camera.Items.Select(setting => setting.Label), Controls(run));
        string[] shown = [.. Content(run).Select(text => text.Text)];
        Assert.Contains("Camera", shown);
        Assert.All(camera.Sections, section => Assert.Contains(section.Title, shown));
        Assert.All(camera.Items, setting => Assert.Contains(setting.Description, shown));
    }

    [Fact]
    public void Opens_on_the_page_it_was_left_on_with_an_empty_search_or_on_the_page_it_is_told()
    {
        using var run = SettingsHost.StartOpen();
        var state = run.Game.State;
        Click(run, SettingsWindow.TabId("camera"));
        Type(run, "shadow");

        state.Toggle();
        run.Ticks(2);
        Assert.False(Has(run, "settings-window"));

        state.Toggle();
        run.Ticks(2);
        Assert.Equal("", run.Element("settings-search").Value);
        Assert.True(run.Element(SettingsWindow.TabId("camera")).Checked);

        state.Show("scene-view");
        run.Ticks(2);
        Assert.True(run.Element(SettingsWindow.TabId("scene-view")).Checked);

        // A page there isn't is no reason to show nothing.
        state.Show("gone");
        run.Ticks(2);
        Assert.True(run.Element(SettingsWindow.TabId("interface")).Checked);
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

                // On the small screen the rest is further down.
                WheelDown(run, Middle(run.FrameOf("settings-content")), 40f);
                CheckShownRows(run, left);
                Assert.Empty(left);
            }
        }
    }

    /// <summary>Checks the rows of these settings that are wholly in sight, takes those off the list and returns them.</summary>
    private static List<Setting> CheckShownRows(HeadlessRun<SettingsHost> run, List<Setting> settings)
    {
        var content = run.FrameOf("settings-content");
        var shown = settings.Where(setting => Inside(content, run.FrameOf(SettingsWindow.RowId(setting.Id)))).ToList();
        foreach (var setting in shown)
        {
            var row = run.FrameOf(SettingsWindow.RowId(setting.Id));
            var control = Control(run, setting.Label).Frame;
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
        string first = SettingsWindow.RowId(LongRow("long", 0));
        string last = SettingsWindow.RowId(LongRow("long", LongPageRows - 1));
        var window = run.FrameOf("settings-window");
        var content = run.FrameOf("settings-content");
        var top = run.FrameOf(first);
        Assert.Equal((SettingsWindow.Width, SettingsWindow.Height), (window.Width, window.Height));
        Assert.True(Inside(content, top));
        Assert.True(run.FrameOf(last).Y >= content.Bottom, "The last row should be out of sight at first.");

        WheelDown(run, Middle(content), 100f);

        Assert.True(Inside(content, run.FrameOf(last)), "The wheel should bring the last row into sight.");
        Assert.True(run.FrameOf(first).Bottom <= content.Y);
        Assert.Equal(window, run.FrameOf("settings-window"));
        Assert.Equal(content, run.FrameOf("settings-content"));

        // Another page starts at its own top, and so does this one when it's picked again.
        Click(run, SettingsWindow.TabId("other"));
        Assert.Equal(top, run.FrameOf(SettingsWindow.RowId(LongRow("other", 0))));
        Click(run, SettingsWindow.TabId("long"));
        Assert.Equal(top, run.FrameOf(first));
    }

    [Fact]
    public void Scrolls_the_tabs_when_there_are_more_than_fit()
    {
        SettingsPage[] pages = [.. Enumerable.Range(0, 30).Select(i => new SettingsPage($"page-{i}", $"Page {i}", []))];
        using var run = SettingsHost.StartOpen(pages);
        var tabs = run.FrameOf("settings-tabs");
        Assert.True(run.FrameOf(SettingsWindow.TabId("page-29")).Y >= tabs.Bottom);

        WheelDown(run, Middle(tabs), 100f);

        Assert.True(Inside(tabs, run.FrameOf(SettingsWindow.TabId("page-29"))));
        Click(run, SettingsWindow.TabId("page-29"));
        Assert.Equal("page-29", run.Game.State.Page);
    }

    [Fact]
    public void Finds_settings_on_every_page_and_shows_them_under_their_pages_titles()
    {
        using var run = SettingsHost.StartOpen();

        const string query = "per";
        Type(run, query);

        var found = SettingsSearch.Find(SettingsCatalog.Pages, query);
        Assert.True(found.Count < SettingsCatalog.All.Count(), "The search should leave something out, or it shows nothing here.");
        Assert.True(found.Select(match => match.Page).Distinct().Count() > 1, "The search should find settings on more than one page.");
        Assert.Equal(query, run.Element("settings-search").Value);
        Assert.Equal(found.Select(match => match.Setting.Label), Controls(run));
        Assert.Contains(Content(run), text => text.Text == $"{found.Count} settings match “{query}”");

        // Each page's title is above the first of its settings and under the last of the page before.
        float above = run.FrameOf("settings-found").Bottom;
        foreach (var page in found.GroupBy(match => match.Page))
        {
            var title = Content(run).Single(text => text.Text == page.Key.Title).Frame;
            Assert.True(title.Y >= above, $"{page.Key.Title} should come after what's found on the pages before it.");
            foreach (var match in page)
            {
                var row = run.FrameOf(SettingsWindow.RowId(match.Setting.Id));
                Assert.True(row.Y >= title.Bottom, $"{match.Setting.Label} should be under {page.Key.Title}.");
                above = row.Bottom;
            }
        }

        Assert.All(Tabs(run), tab => Assert.False(tab.Checked));

        // Escape empties the field and goes no further, so it doesn't close the window as well.
        run.Input.Press(Key.Escape);
        run.Ticks(3);

        Assert.Equal("", run.Game.State.Query);
        Assert.Equal(0, run.Game.Escapes);
        Assert.Equal(SettingsCatalog.Pages[0].Items.Select(setting => setting.Label), Controls(run));
        Assert.True(Tabs(run)[0].Checked);
    }

    [Fact]
    public void Dims_the_tabs_of_pages_with_nothing_found()
    {
        using var run = SettingsHost.StartOpen();
        float Ink(string title) => run.ShownText.First(text => text.Text == title && text.Frame.X < run.FrameOf("settings-content").X).Color.A;
        Assert.Equal([1f, 1f, 1f], [Ink("Interface"), Ink("Camera"), Ink("Scene view")]);

        Type(run, "sun shadows");

        Assert.Equal("1 setting matches “sun shadows”", Content(run)[0].Text);
        Assert.True(Ink("Interface") < 0.6f);
        Assert.True(Ink("Camera") < 0.6f);
        Assert.Equal(1f, Ink("Scene view"));
    }

    [Fact]
    public void Empties_the_search_with_the_button_in_the_field()
    {
        using var run = SettingsHost.StartOpen();
        Assert.False(Has(run, "settings-clear"));
        Type(run, "shadow");
        var field = run.FrameOf("settings-search");
        Assert.True(Inside(field, run.FrameOf("settings-clear")));
        Assert.True(run.ShownText.First(text => text.Text == "shadow").Frame.Right <= run.FrameOf("settings-clear").X);

        Click(run, "settings-clear");

        Assert.Equal("", run.Element("settings-search").Value);
        Assert.False(Has(run, "settings-clear"));
        Assert.True(Tabs(run)[0].Checked);
    }

    [Fact]
    public void Scrolls_a_search_that_finds_a_lot_and_starts_each_one_at_its_top()
    {
        using var run = SettingsHost.StartOpen([LongPage("long", "Switch"), LongPage("other", "Lever")]);
        Type(run, "many");
        var content = run.FrameOf("settings-content");
        string last = SettingsWindow.RowId(LongRow("other", LongPageRows - 1));
        Assert.Equal(2 * LongPageRows, Controls(run).Length);
        Assert.True(run.FrameOf(last).Y >= content.Bottom);

        WheelDown(run, Middle(content), 200f);
        Assert.True(Inside(content, run.FrameOf(last)), "The wheel should bring the last setting found into sight.");
        Assert.Equal(content, run.FrameOf("settings-content"));

        Type(run, " lever");
        Assert.Equal(LongPageRows, Controls(run).Length);
        Assert.True(Inside(content, run.FrameOf(SettingsWindow.RowId(LongRow("other", 0)))), "Another search should start at its top.");
    }

    [Fact]
    public void Says_so_when_a_search_finds_nothing()
    {
        using var run = SettingsHost.StartOpen();

        Type(run, "xyz");

        Assert.Empty(Controls(run));
        Assert.Equal(["No settings match “xyz”."], Content(run).Select(text => text.Text));
        Assert.True(Inside(run.FrameOf("settings-content"), run.FrameOf("settings-empty")));
    }

    [Fact]
    public void Leaves_the_search_for_the_page_whose_tab_is_clicked()
    {
        using var run = SettingsHost.StartOpen();
        Type(run, "shadow");

        Click(run, SettingsWindow.TabId("camera"));

        Assert.Equal("", run.Game.State.Query);
        Assert.Equal("", run.Element("settings-search").Value);
        Assert.Equal([false, true, false], Tabs(run).Select(tab => tab.Checked));
        Assert.Equal(SettingsCatalog.Pages[1].Items.Select(setting => setting.Label), Controls(run));
    }

    [Fact]
    public void Changes_a_setting_that_is_on_or_off()
    {
        using var run = SettingsHost.StartOpen(page: "scene-view");
        var store = run.Game.Store;
        int revision = store.Revision;
        Assert.True(Control(run, "Grid").Checked);

        ClickAt(run, Middle(Control(run, "Grid").Frame));

        Assert.False(store.Values.ShowGrid);
        Assert.Equal(revision + 1, store.Revision);
        Assert.False(Control(run, "Grid").Checked);
    }

    [Fact]
    public void Changes_a_setting_with_a_slider_and_says_its_value()
    {
        using var run = SettingsHost.StartOpen(page: "camera");
        var store = run.Game.Store;
        int revision = store.Revision;
        var slider = Control(run, "Field of view").Frame;
        Assert.Equal("50", Control(run, "Field of view").Value);

        // Held and dragged, it changes on the way, and the row stays where it is.
        run.Input.MoveMouse(Middle(slider));
        run.Input.Hold(MouseButton.Left);
        run.Ticks(2);
        Assert.Equal(60f, store.Values.FieldOfView);
        run.Input.MoveMouse(new Vector2(slider.Right + 300f, slider.Y));
        run.Ticks(2);
        run.Input.Release(MouseButton.Left);
        run.Ticks(2);

        Assert.Equal(100f, store.Values.FieldOfView);
        Assert.True(store.Revision >= revision + 2);
        Assert.Equal("100", Control(run, "Field of view").Value);
        Assert.Equal(slider, Control(run, "Field of view").Frame);
        Assert.Contains(Content(run), text => text.Text == "100°");
        Assert.True(run.Game.State.Open, "Letting go beside the window should only let go of the slider.");
    }

    [Fact]
    public void Changes_a_setting_with_a_choice()
    {
        using var run = SettingsHost.StartOpen();
        var store = run.Game.Store;
        int revision = store.Revision;
        Assert.Equal("100%", Control(run, "Interface scale").Value);

        ClickAt(run, Middle(Control(run, "Interface scale").Frame));
        var items = run.Elements.Where(element => element.Role == UiRole.MenuItem).ToList();
        Assert.Equal(["75%", "100%", "125%", "150%", "175%", "200%"], items.Select(item => item.Label));
        ClickAt(run, Middle(items[3].Frame));

        Assert.Equal(1.5f, store.Values.InterfaceScale);
        Assert.Equal(revision + 1, store.Revision);
        Assert.Equal("150%", Control(run, "Interface scale").Value);
        Assert.True(run.Game.State.Open);
    }

    [Fact]
    public void Changes_a_setting_among_what_a_search_found()
    {
        using var run = SettingsHost.StartOpen();
        var store = run.Game.Store;
        int revision = store.Revision;
        Type(run, "contact");

        ClickAt(run, Middle(Control(run, "Contact shadows").Frame));

        Assert.False(store.Values.ContactShadows);
        Assert.Equal(revision + 1, store.Revision);
        Assert.False(Control(run, "Contact shadows").Checked);
        Assert.Equal("contact", run.Game.State.Query);
    }

    [Fact]
    public void Puts_a_setting_back_as_it_started_with_a_right_click_on_its_control()
    {
        var store = new SettingsStore();
        store.Change(settings =>
        {
            settings.FieldOfView = 80f;
            settings.InvertLook = true;
        });
        using var run = SettingsHost.StartOpen(store: store, page: "camera");
        int revision = store.Revision;
        Assert.Equal("80", Control(run, "Field of view").Value);

        RightClickAt(run, Middle(Control(run, "Field of view").Frame));

        Assert.Equal(50f, store.Values.FieldOfView);
        Assert.Equal("50", Control(run, "Field of view").Value);
        Assert.Contains(Content(run), text => text.Text == "50°");
        Assert.True(store.Values.InvertLook, "A right click on one setting should leave the others.");

        RightClickAt(run, Middle(Control(run, "Invert vertical look").Frame));

        Assert.False(store.Values.InvertLook);
        Assert.False(Control(run, "Invert vertical look").Checked);
        Assert.Equal(revision + 2, store.Revision);
        Assert.True(run.Game.State.Open);
    }

    [Fact]
    public void Puts_a_choice_back_with_a_right_click_and_opens_no_menu()
    {
        var store = new SettingsStore();
        store.Change(settings => settings.InterfaceScale = 1.5f);
        using var run = SettingsHost.StartOpen(store: store);
        Assert.Equal("150%", Control(run, "Interface scale").Value);

        RightClickAt(run, Middle(Control(run, "Interface scale").Frame));

        Assert.Equal(1f, store.Values.InterfaceScale);
        Assert.Equal("100%", Control(run, "Interface scale").Value);
        Assert.DoesNotContain(run.Elements, element => element.Role == UiRole.MenuItem);
    }

    [Fact]
    public void Puts_a_setting_back_with_a_right_click_anywhere_on_its_row()
    {
        var store = new SettingsStore();
        using var run = SettingsHost.StartOpen(store: store, page: "scene-view");
        var row = run.FrameOf(SettingsWindow.RowId("scene-view.grid"));
        var does = Content(run).Single(text => text.Text.StartsWith("Draws lines")).Frame;

        // On what the setting does, and in the row's empty corner.
        foreach (var place in new[] { Middle(does), new Vector2(row.X + 3f, row.Y + 3f) })
        {
            store.Change(settings => settings.ShowGrid = false);
            run.Ticks(2);
            Assert.False(Control(run, "Grid").Checked);

            RightClickAt(run, place);

            Assert.True(store.Values.ShowGrid);
            Assert.True(Control(run, "Grid").Checked);
        }
    }

    [Fact]
    public void Changes_nothing_with_a_right_click_on_a_setting_that_is_as_it_started_or_beside_the_settings()
    {
        var store = new SettingsStore();
        store.Change(settings => settings.SunShadows = false);
        store.Save();
        using var run = SettingsHost.StartOpen(store: store, page: "scene-view");
        int revision = store.Revision;

        // The grid is on, as it is to begin with.
        RightClickAt(run, Middle(Control(run, "Grid").Frame));
        Assert.True(store.Values.ShowGrid);

        // The page's title and a tab have no setting to put back.
        RightClickAt(run, Middle(Content(run).First(text => text.Text == "Scene view").Frame));
        RightClickAt(run, Middle(run.FrameOf(SettingsWindow.TabId("camera"))));

        Assert.False(store.Values.SunShadows);
        Assert.Equal(revision, store.Revision);
        Assert.False(store.Unsaved);
        Assert.Equal([false, false, true], Tabs(run).Select(tab => tab.Checked));
        Assert.True(run.Game.State.Open);
    }

    [Fact]
    public void Puts_a_setting_back_with_a_right_click_among_what_a_search_found()
    {
        var store = new SettingsStore();
        store.Change(settings =>
        {
            settings.ContactShadows = false;
            settings.ZoomSpeed = 2.5f;
        });
        using var run = SettingsHost.StartOpen(store: store);
        Type(run, "contact");

        RightClickAt(run, Middle(Control(run, "Contact shadows").Frame));

        Assert.True(store.Values.ContactShadows);
        Assert.True(Control(run, "Contact shadows").Checked);
        Assert.Equal(2.5f, store.Values.ZoomSpeed);
        Assert.Equal("contact", run.Game.State.Query);
    }

    [Fact]
    public void Builds_a_row_again_only_after_a_change()
    {
        int reads = 0;
        var counted = new ToggleSetting("counted", "Counted", "Counts how often it's read.", settings => { reads++; return settings.ShowGrid; }, (settings, on) => settings.ShowGrid = on);
        using var run = SettingsHost.StartOpen([new SettingsPage("page", "Page", [new SettingsSection("Section", [counted])])]);
        int built = reads;

        run.Ticks(20);
        Assert.Equal(built, reads);

        run.Game.Store.Change(settings => settings.ShowGrid = false);
        run.Ticks(2);
        Assert.Equal(built + 1, reads);
        Assert.False(Control(run, "Counted").Checked);
    }

    [Fact]
    public void Closes_with_its_button_and_with_a_click_beside_it_but_not_on_an_empty_part_of_it()
    {
        using var run = SettingsHost.StartOpen();
        var state = run.Game.State;
        var window = run.FrameOf("settings-window");
        var tabs = run.FrameOf("settings-tabs");
        var content = run.FrameOf("settings-content");

        // The header, the room under the tabs, the room under the settings, and the window's very edge.
        ClickAt(run, new Vector2(window.X + window.Width / 2f, window.Y + 12f));
        ClickAt(run, new Vector2(tabs.X + 40f, tabs.Bottom - 20f));
        ClickAt(run, new Vector2(content.X + 40f, content.Bottom - 20f));
        ClickAt(run, new Vector2(window.Right - 0.5f, window.Y + 200f));
        Assert.True(state.Open);
        Assert.Equal(0, run.Game.Clicks);

        Click(run, "settings-close");
        Assert.False(state.Open);
        Assert.False(Has(run, "settings-window"));

        state.Show();
        run.Ticks(2);
        ClickAt(run, new Vector2(window.Right + 10f, window.Y + 200f));
        Assert.False(state.Open);
        Assert.Equal(0, run.Game.Clicks);
        Assert.Equal(0, run.Game.Presses);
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

        string last = SettingsWindow.RowId("camera.fast-flight");
        Assert.True(run.FrameOf(last).Y >= content.Bottom);
        WheelDown(run, Middle(content), 40f);

        Assert.True(Inside(content, run.FrameOf(last)));
        Assert.Equal(window, run.FrameOf("settings-window"));
    }
}
