using System.Globalization;
using System.Reflection;
using SuperEditor.Settings;

namespace SuperEditor.Tests.Settings;

public class SettingsCatalogTests
{
    private static readonly PropertyInfo[] Values = typeof(EditorSettings).GetProperties(BindingFlags.Public | BindingFlags.Instance);

    /// <summary>The settings that have a value of their own. The shortcuts share one and the quality writes those of others, and both have tests of their own.</summary>
    private static readonly Setting[] Alone = [.. SettingsCatalog.All.Where(setting => setting is not (ShortcutSetting or ProfileSetting))];

    private static readonly string[] AloneNames = [.. Values.Select(value => value.Name).Where(name => name != nameof(EditorSettings.Shortcuts)).Order()];

    /// <summary>Gives a setting a value it can have and doesn't have now, and says whether it reads back.</summary>
    private static bool Alter(Setting setting, EditorSettings settings) => setting switch
    {
        ToggleSetting toggle => Write(toggle, settings, !toggle.Get(settings)),
        NumberSetting number => Write(number, settings, number.Get(settings) == number.Min ? number.Max : number.Min),
        ChoiceSetting choice => Write(choice, settings, choice.Choices.First(option => option != choice.Get(settings))),
        _ => throw new InvalidOperationException($"{setting.Id} is a kind of setting this test doesn't know."),
    };

    private static bool Write<T>(Setting<T> setting, EditorSettings settings, T value)
        where T : IEquatable<T>
    {
        setting.Set(settings, value);
        return setting.Get(settings).Equals(value);
    }

    /// <summary>The names of the values a setting writes.</summary>
    private static IEnumerable<string> WrittenBy(Setting setting)
    {
        var before = new EditorSettings();
        var after = new EditorSettings();
        Alter(setting, after);
        return Values.Where(value => value.Name != nameof(EditorSettings.Shortcuts) && !Equals(value.GetValue(before), value.GetValue(after))).Select(value => value.Name);
    }

    [Fact]
    public void Has_the_pages_in_the_order_of_their_tabs()
    {
        Assert.Equal(["interface", "camera", "scene-view", "shortcuts"], SettingsCatalog.Pages.Select(page => page.Id));
        Assert.Equal(["Interface", "Camera", "Scene view", "Shortcuts"], SettingsCatalog.Pages.Select(page => page.Title));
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
            Assert.Contains(choice.Get(defaults), choice.Choices));
    }

    [Fact]
    public void Has_exactly_one_setting_for_every_value_the_editor_keeps()
    {
        var written = Alone.SelectMany(WrittenBy).Order();

        Assert.Equal(AloneNames, written);
        Assert.All(Alone, setting => Assert.Single(WrittenBy(setting)));
    }

    [Fact]
    public void Knows_whether_a_setting_was_changed_and_puts_it_back_and_leaves_the_others()
    {
        var defaults = new EditorSettings();

        Assert.All(Alone, setting =>
        {
            Assert.True(setting.IsDefault(defaults), $"{setting.Id} should start as it is to begin with.");
            var settings = new EditorSettings();
            Assert.All(Alone, each => Assert.True(Alter(each, settings), $"{each.Id} doesn't read what it writes."));
            Assert.False(setting.IsDefault(settings), $"{setting.Id} was changed.");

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
