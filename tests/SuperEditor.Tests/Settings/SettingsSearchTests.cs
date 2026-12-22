using SuperEditor.Settings;

namespace SuperEditor.Tests.Settings;

public class SettingsSearchTests
{
    /// <summary>Two pages where each setting has words that nothing else has.</summary>
    private static readonly IReadOnlyList<SettingsPage> Pages =
    [
        new SettingsPage("sound", "Sound",
        [
            new SettingsSection("Speakers", [Toggle("mute", "Mute", "Silences everything at once.", "quiet"), Toggle("bass", "Bass", "Deepens the low notes.")]),
            new SettingsSection("Voices", [Toggle("captions", "Captions", "Writes out what's said.", "subtitles", "deaf")]),
        ]),
        new SettingsPage("picture", "Picture",
        [
            new SettingsSection("Brightness", [Toggle("night", "Night mode", "Dims the picture, and keeps it quiet on the eyes.", "dark")]),
        ]),
    ];

    private static ToggleSetting Toggle(string id, string label, string description, params string[] keywords) =>
        new(id, label, description, _ => false, (_, _) => { }) { Keywords = keywords };

    private static IEnumerable<string> Found(string query) => SettingsSearch.Find(Pages, query).Select(match => match.Setting.Id);

    [Theory]
    [InlineData("Bass", "bass")]
    [InlineData("deepens", "bass")]
    [InlineData("subtitles", "captions")]
    [InlineData("voices", "captions")]
    [InlineData("brightness", "night")]
    public void Finds_a_setting_by_its_label_description_keywords_and_section(string query, string expected)
    {
        Assert.Equal([expected], Found(query));
    }

    [Fact]
    public void Finds_everything_on_a_page_by_the_pages_title()
    {
        Assert.Equal(["mute", "bass", "captions"], Found("sound"));
    }

    [Fact]
    public void Says_which_page_and_section_a_setting_is_in()
    {
        var match = Assert.Single(SettingsSearch.Find(Pages, "captions"));

        Assert.Same(Pages[0], match.Page);
        Assert.Same(Pages[0].Sections[1], match.Section);
        Assert.Same(Pages[0].Sections[1].Items[0], match.Setting);
    }

    [Theory]
    [InlineData("CAPTIONS")]
    [InlineData("captions")]
    [InlineData("SubTitles")]
    public void Takes_capitals_and_small_letters_as_the_same(string query)
    {
        Assert.Equal(["captions"], Found(query));
    }

    [Fact]
    public void Finds_by_the_start_of_a_word_as_it_is_typed()
    {
        Assert.Equal(["captions"], Found("subt"));
    }

    [Fact]
    public void Needs_every_word_and_takes_them_in_any_order_and_from_any_of_a_settings_texts()
    {
        Assert.Equal(["mute", "bass"], Found("speakers"));
        Assert.Equal(["bass"], Found("speakers notes"));
        Assert.Equal(["bass"], Found("  notes \t sound  bass "));
        Assert.Empty(Found("speakers subtitles"));
    }

    [Fact]
    public void Finds_settings_on_every_page_in_the_pages_order()
    {
        var matches = SettingsSearch.Find(Pages, "quiet");

        Assert.Equal(["mute", "night"], matches.Select(match => match.Setting.Id));
        Assert.Equal(["sound", "picture"], matches.Select(match => match.Page.Id));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \t ")]
    [InlineData("aubergine")]
    public void Finds_nothing_for_no_words_or_words_that_are_nowhere(string query)
    {
        Assert.Empty(Found(query));
    }

    [Theory]
    [InlineData("dpi", "interface.scale")]
    [InlineData("fov", "camera.field-of-view")]
    [InlineData("sensitivity", "camera.turn-speed")]
    [InlineData("wheel", "interface.scroll-speed")]
    [InlineData("wheel", "camera.zoom-speed")]
    [InlineData("wasd", "camera.fly-speed")]
    [InlineData("ao", "scene-view.ambient-occlusion")]
    [InlineData("aa", "scene-view.anti-aliasing")]
    [InlineData("smooth", "scene-view.anti-aliasing")]
    public void Finds_the_editors_own_settings_by_the_words_people_use_for_them(string query, string expected)
    {
        Assert.Contains(expected, SettingsSearch.Find(SettingsCatalog.Pages, query).Select(match => match.Setting.Id));
    }
}
