using Super;
using SuperEditor.Remembering;
using SuperEditor.Settings;

namespace SuperEditor.Tests.Settings;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    /// <summary>The settings as a run of the editor finds them in the folder.</summary>
    private Remembered<EditorSettings> Kept() => new EditorMemory(new UserData(_folder.Root)).Of<EditorSettings>("The settings");

    [Fact]
    public void Tells_what_shows_the_settings_about_every_change()
    {
        var store = new SettingsStore();
        var values = store.Values;
        Assert.Equal(50f, values.FieldOfView);
        Assert.Equal(0, store.Revision);

        store.Change(settings => settings.ShowGrid = false);
        Assert.Equal(1, store.Revision);

        store.Change(settings => settings.TurnSpeed = 2f);
        Assert.Equal(2, store.Revision);
        Assert.Same(values, store.Values);
        Assert.True(values is { ShowGrid: false, TurnSpeed: 2f });
    }

    [Fact]
    public void Puts_a_setting_back_and_counts_that_as_a_change_only_when_it_was_another()
    {
        int saves = 0;
        var store = new SettingsStore(new Remembered<EditorSettings>(save: () => saves++));
        var turn = SettingsCatalog.All.Single(setting => setting.Id == "camera.turn-speed");

        store.Reset(turn);
        Assert.Equal((0, 0), (store.Revision, saves));

        store.Change(settings => settings.TurnSpeed = 2f);
        store.Change(settings => settings.FlySpeed = 3f);
        store.Reset(turn);

        Assert.Equal(1f, store.Values.TurnSpeed);
        Assert.Equal(3f, store.Values.FlySpeed);
        Assert.Equal((3, 3), (store.Revision, saves));
    }

    [Theory]
    [InlineData("camera.field-of-view", 400f, 100f)]
    [InlineData("camera.turn-speed", -2f, 0.25f)]
    [InlineData("camera.zoom-speed", float.NaN, 1f)]
    [InlineData("camera.fly-speed", float.PositiveInfinity, 1f)]
    [InlineData("camera.fast-flight", float.NegativeInfinity, 3f)]
    // A choice takes the nearest there is.
    [InlineData("interface.scale", 1.3f, 1.25f)]
    [InlineData("interface.scale", 0f, 0.75f)]
    [InlineData("interface.scale", 9f, 2f)]
    [InlineData("interface.scale", float.NaN, 1f)]
    // Between two steps of the slider is no reason to move it.
    [InlineData("camera.field-of-view", 52.5f, 52.5f)]
    public void Puts_a_value_a_setting_cant_have_right_without_calling_it_a_change(string id, float given, float expected)
    {
        int saves = 0;
        var values = new EditorSettings { SunShadows = false };
        var setting = SettingsCatalog.All.OfType<Setting<float>>().Single(setting => setting.Id == id);
        setting.Set(values, given);

        var store = new SettingsStore(new Remembered<EditorSettings>(values, () => saves++));

        Assert.Same(values, store.Values);
        Assert.Equal(expected, setting.Get(values));
        Assert.False(values.SunShadows);
        Assert.Equal((0, 0), (store.Revision, saves));
    }

    [Fact]
    public void Keeps_every_change_for_the_next_run()
    {
        var store = new SettingsStore(Kept());
        store.Change(settings => settings.FieldOfView = 70f);
        store.Change(settings => settings.AntiAliasing = false);

        var next = new SettingsStore(Kept());

        Assert.True(next.Values is { FieldOfView: 70f, AntiAliasing: false, ShowGrid: true });
        Assert.Equal(0, next.Revision);
    }

    [Fact]
    public void Puts_right_a_file_edited_by_hand()
    {
        Directory.CreateDirectory(_folder.Root);
        _folder.WriteFile("EditorSettings.json", """{ "FieldOfView": 1e999, "FlySpeed": 12, "ShowGrid": false }""");

        var store = new SettingsStore(Kept());

        Assert.True(store.Values is { FieldOfView: 50f, FlySpeed: 4f, ShowGrid: false });
    }
}
