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
        new(id, label, description, keywords, _ => false, (_, _) => { });

    private static IEnumerable<string> Found(IReadOnlyList<SettingsPage> pages, string query) =>
        SettingsSearch.Find(pages, query).SelectMany(page => page).Select(setting => setting.Id);

    [Theory]
    // By the label, the description, the keywords, and the titles of the section and the page.
    [InlineData("Bass", "bass")]
    [InlineData("deepens", "bass")]
    [InlineData("subtitles", "captions")]
    [InlineData("voices", "captions")]
    [InlineData("brightness", "night")]
    [InlineData("sound", "mute", "bass", "captions")]
    // Capitals and small letters are the same, and the start of a word is enough.
    [InlineData("CAPTIONS", "captions")]
    [InlineData("captions", "captions")]
    [InlineData("SubTitles", "captions")]
    [InlineData("subt", "captions")]
    // Every word counts, in any order and from any of a setting's texts.
    [InlineData("speakers", "mute", "bass")]
    [InlineData("speakers notes", "bass")]
    [InlineData("  notes \t sound  bass ", "bass")]
    [InlineData("speakers subtitles")]
    // No words, or words that are nowhere.
    [InlineData("")]
    [InlineData("   \t ")]
    [InlineData("aubergine")]
    public void Finds_the_settings_that_have_every_word(string query, params string[] expected) =>
        Assert.Equal(expected, Found(Pages, query));

    [Fact]
    public void Finds_settings_on_every_page_in_the_pages_order_and_says_which_page_each_is_on()
    {
        var found = SettingsSearch.Find(Pages, "quiet");

        Assert.Equal(Pages, found.Select(page => page.Key));
        Assert.Same(Pages[0].Sections[0].Items[0], Assert.Single(found[Pages[0]]));
        Assert.Same(Pages[1].Sections[0].Items[0], Assert.Single(found[Pages[1]]));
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
    public void Finds_the_editors_own_settings_by_the_words_people_use_for_them(string query, string expected) =>
        Assert.Contains(expected, Found(SettingsCatalog.Pages, query));
}
