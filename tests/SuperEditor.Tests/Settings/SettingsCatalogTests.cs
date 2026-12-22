using System.Globalization;
using System.Reflection;
using SuperEditor.Settings;

namespace SuperEditor.Tests.Settings;

public class SettingsCatalogTests
{
    private static readonly PropertyInfo[] Values = typeof(EditorSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance);

    /// <summary>Gives a setting a value it can have and doesn't have now, and says whether it reads back.</summary>
    private static bool Alter(Setting setting, EditorSettings settings)
    {
        switch (setting)
        {
            case ToggleSetting toggle:
                bool on = !toggle.Get(settings);
                toggle.Set(settings, on);
                return toggle.Get(settings) == on;
            case NumberSetting number:
                float to = number.Get(settings) == number.Min ? number.Max : number.Min;
                number.Set(settings, to);
                return number.Get(settings) == to;
            case ChoiceSetting choice:
                float chosen = choice.Choices.First(option => option.Value != choice.Get(settings)).Value;
                choice.Set(settings, chosen);
                return choice.Get(settings) == chosen;
            default:
                throw new InvalidOperationException($"{setting.Id} is a kind of setting this test doesn't know.");
        }
    }

    /// <summary>The names of the values a setting writes.</summary>
    private static IEnumerable<string> WrittenBy(Setting setting)
    {
        var before = new EditorSettings();
        var after = new EditorSettings();
        Alter(setting, after);
        return Values.Where(value => !Equals(value.GetValue(before), value.GetValue(after))).Select(value => value.Name);
    }

    [Fact]
    public void Has_the_pages_in_the_order_of_their_tabs()
    {
        Assert.Equal(["interface", "camera", "scene-view"], SettingsCatalog.Pages.Select(page => page.Id));
        Assert.Equal(["Interface", "Camera", "Scene view"], SettingsCatalog.Pages.Select(page => page.Title));
        Assert.Same(SettingsCatalog.Pages, SettingsCatalog.Pages);
        Assert.Equal(SettingsCatalog.Pages.SelectMany(page => page.Sections).SelectMany(section => section.Items), SettingsCatalog.All);
    }

    [Fact]
    public void Gives_every_setting_an_id_of_its_own_that_starts_with_its_page()
    {
        var ids = SettingsCatalog.All.Select(setting => setting.Id).ToList();

        Assert.Equal(ids.Distinct(), ids);
        Assert.All(SettingsCatalog.Pages, page => Assert.All(page.Items, setting => Assert.StartsWith(page.Id + ".", setting.Id)));
    }

    [Fact]
    public void Says_what_every_setting_does_in_one_sentence()
    {
        Assert.All(SettingsCatalog.All, setting =>
        {
            Assert.NotEmpty(setting.Label);
            Assert.EndsWith(".", setting.Description);
            Assert.Equal(1, setting.Description.Count(letter => letter == '.'));
            Assert.NotEmpty(setting.Keywords);
        });
    }

    [Fact]
    public void Starts_every_number_inside_its_range_and_on_a_step()
    {
        var defaults = new EditorSettings();

        Assert.All(SettingsCatalog.All.OfType<NumberSetting>(), number =>
        {
            float value = number.Get(defaults);
            Assert.InRange(value, number.Min, number.Max);

            float steps = (value - number.Min) / number.Step;
            Assert.Equal(MathF.Round(steps), steps, 3);
            float all = (number.Max - number.Min) / number.Step;
            Assert.Equal(MathF.Round(all), all, 3);
        });
    }

    [Fact]
    public void Starts_every_choice_on_one_of_its_choices()
    {
        var defaults = new EditorSettings();

        Assert.All(SettingsCatalog.All.OfType<ChoiceSetting>(), choice =>
            Assert.Contains(choice.Get(defaults), choice.Choices.Select(option => option.Value)));
    }

    [Fact]
    public void Has_exactly_one_setting_for_every_value_the_editor_keeps()
    {
        var written = SettingsCatalog.All.SelectMany(WrittenBy).Order();

        Assert.Equal(Values.Select(value => value.Name).Order(), written);
        Assert.All(SettingsCatalog.All, setting => Assert.Single(WrittenBy(setting)));
    }

    [Fact]
    public void Reads_back_what_it_wrote()
    {
        var settings = new EditorSettings();

        Assert.All(SettingsCatalog.All, setting => Assert.True(Alter(setting, settings), $"{setting.Id} doesn't read what it writes."));
    }

    [Fact]
    public void Knows_whether_a_setting_is_as_the_editor_starts_with_it()
    {
        var settings = new EditorSettings();

        Assert.All(SettingsCatalog.All, setting =>
        {
            Assert.True(setting.IsDefault(settings), $"{setting.Id} should start as it is to begin with.");
            Alter(setting, settings);
            Assert.False(setting.IsDefault(settings), $"{setting.Id} was changed.");
        });
    }

    [Fact]
    public void Puts_one_setting_back_as_the_editor_starts_with_it_and_leaves_the_others()
    {
        var defaults = new EditorSettings();

        Assert.All(SettingsCatalog.All, setting =>
        {
            var settings = new EditorSettings();
            foreach (var each in SettingsCatalog.All)
            {
                Alter(each, settings);
            }

            var before = Values.ToDictionary(value => value.Name, value => value.GetValue(settings));
            setting.Reset(settings);

            string mine = Assert.Single(WrittenBy(setting));
            Assert.True(setting.IsDefault(settings));
            Assert.All(Values, value => Assert.Equal(
                value.Name == mine ? value.GetValue(defaults) : before[value.Name],
                value.GetValue(settings)));
        });
    }

    [Theory]
    [InlineData("camera.turn-speed", 1f, "1×")]
    [InlineData("camera.turn-speed", 0.25f, "0.25×")]
    [InlineData("camera.fast-flight", 1.5f, "1.5×")]
    [InlineData("camera.field-of-view", 50f, "50°")]
    public void Reads_a_number_the_same_way_in_every_language(string id, float value, string expected)
    {
        var number = SettingsCatalog.All.OfType<NumberSetting>().Single(setting => setting.Id == id);
        var before = CultureInfo.CurrentCulture;
        try
        {
            // Danish writes one and a half as 1,5.
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("da-DK");
            Assert.Equal(expected, number.Format(value));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
