using Super;
using SuperEditor.Settings;

namespace SuperEditor.Tests.Settings;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "super-editor-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Starts_with_the_defaults_and_nothing_to_save()
    {
        var store = new SettingsStore();

        Assert.Equal(50f, store.Values.FieldOfView);
        Assert.Equal(0, store.Revision);
        Assert.False(store.Unsaved);
    }

    [Fact]
    public void Tells_what_shows_the_settings_about_every_change()
    {
        var store = new SettingsStore();
        var values = store.Values;

        store.Change(settings => settings.ShowGrid = false);
        Assert.Equal(1, store.Revision);
        Assert.True(store.Unsaved);

        store.Change(settings => settings.TurnSpeed = 2f);
        Assert.Equal(2, store.Revision);
        Assert.Same(values, store.Values);
        Assert.True(values is { ShowGrid: false, TurnSpeed: 2f });
    }

    [Fact]
    public void Puts_a_setting_back_and_counts_that_as_a_change_only_when_it_was_another()
    {
        var store = new SettingsStore();
        var turn = SettingsCatalog.All.Single(setting => setting.Id == "camera.turn-speed");

        store.Reset(turn);
        Assert.Equal(0, store.Revision);
        Assert.False(store.Unsaved);

        store.Change(settings => settings.TurnSpeed = 2f);
        store.Change(settings => settings.FlySpeed = 3f);
        store.Save();
        store.Reset(turn);

        Assert.Equal(1f, store.Values.TurnSpeed);
        Assert.Equal(3f, store.Values.FlySpeed);
        Assert.Equal(3, store.Revision);
        Assert.True(store.Unsaved);
    }

    [Fact]
    public void Saves_once_for_all_the_changes_since_the_last_save()
    {
        int saves = 0;
        var store = new SettingsStore(save: () => saves++);

        store.Save();
        Assert.Equal(0, saves);

        store.Change(settings => settings.FlySpeed = 2f);
        store.Change(settings => settings.FlySpeed = 3f);
        store.Save();
        store.Save();
        Assert.Equal(1, saves);
        Assert.False(store.Unsaved);

        store.Change(settings => settings.FlySpeed = 4f);
        store.Save();
        Assert.Equal(2, saves);
    }

    [Fact]
    public void Tries_again_after_a_save_that_failed()
    {
        bool full = true;
        var store = new SettingsStore(save: () =>
        {
            if (full)
            {
                throw new IOException("The disk is full.");
            }
        });
        store.Change(settings => settings.InvertLook = true);

        Assert.Throws<IOException>(store.Save);
        Assert.True(store.Unsaved);

        full = false;
        store.Save();
        Assert.False(store.Unsaved);
    }

    [Fact]
    public void Puts_values_no_setting_can_have_right_without_calling_it_a_change()
    {
        int saves = 0;
        var values = new EditorSettings
        {
            FieldOfView = 400f,
            TurnSpeed = -2f,
            ZoomSpeed = float.NaN,
            FlySpeed = float.PositiveInfinity,
            FastFlight = float.NegativeInfinity,
            InterfaceScale = 1.3f,
        };

        var store = new SettingsStore(values, () => saves++);

        Assert.Same(values, store.Values);
        Assert.Equal(100f, values.FieldOfView);
        Assert.Equal(0.25f, values.TurnSpeed);
        Assert.Equal(1f, values.ZoomSpeed);
        Assert.Equal(1f, values.FlySpeed);
        Assert.Equal(3f, values.FastFlight);
        Assert.Equal(1.25f, values.InterfaceScale);
        Assert.Equal(0, store.Revision);
        Assert.False(store.Unsaved);

        store.Save();
        Assert.Equal(0, saves);
    }

    [Theory]
    [InlineData(0f, 0.75f)]
    [InlineData(9f, 2f)]
    [InlineData(float.NaN, 1f)]
    public void Takes_the_nearest_choice_to_a_value_that_is_not_one(float scale, float expected)
    {
        Assert.Equal(expected, new SettingsStore(new EditorSettings { InterfaceScale = scale }).Values.InterfaceScale);
    }

    [Fact]
    public void Leaves_a_value_between_two_steps_as_it_is()
    {
        var store = new SettingsStore(new EditorSettings { FieldOfView = 52.5f, SunShadows = false });

        Assert.Equal(52.5f, store.Values.FieldOfView);
        Assert.False(store.Values.SunShadows);
    }

    [Fact]
    public void Keeps_what_was_saved_for_the_next_run_and_nothing_that_was_not()
    {
        var store = SettingsStore.From(new UserData(_folder));
        store.Change(settings => settings.FieldOfView = 70f);
        store.Change(settings => settings.AntiAliasing = false);
        store.Save();
        store.Change(settings => settings.ShowGrid = false);

        var next = SettingsStore.From(new UserData(_folder));

        Assert.True(next.Values is { FieldOfView: 70f, AntiAliasing: false, ShowGrid: true });
        Assert.Equal(0, next.Revision);
        Assert.False(next.Unsaved);
    }

    [Fact]
    public void Puts_right_a_file_edited_by_hand()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "EditorSettings.json"), """{ "FieldOfView": 1e999, "FlySpeed": 12, "ShowGrid": false }""");

        var store = SettingsStore.From(new UserData(_folder));

        Assert.True(store.Values is { FieldOfView: 50f, FlySpeed: 4f, ShowGrid: false });
    }
}
