using System.Reflection;
using Super;
using SuperEditor.Keyboard;
using SuperEditor.Remembering;
using SuperEditor.Settings;

namespace SuperEditor.Tests.Keyboard;

public class ShortcutsTests
{
    [Fact]
    public void Lists_every_shortcut_there_is_once()
    {
        var made = typeof(Shortcuts).GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(property => property.PropertyType == typeof(Shortcut))
            .Select(property => ((Shortcut)property.GetValue(null)!).Id)
            .Order();

        Assert.Equal(made, Shortcuts.All.Select(shortcut => shortcut.Id).Order());
        Assert.Distinct(Shortcuts.All.Select(shortcut => shortcut.Id));
        Assert.Equal(Shortcuts.All.Select(shortcut => shortcut.Id), SettingsCatalog.Pages.Single(page => page.Id == "shortcuts").Items.Select(setting => setting.Id));
    }

    [Fact]
    public void Starts_with_the_keys_it_had_and_with_none_that_clash()
    {
        var settings = new EditorSettings();

        Assert.Equal("F5", Shortcuts.Play.Shown(settings));
        Assert.Equal("F6", Shortcuts.Stop.Shown(settings));
        Assert.Equal("Ctrl+Shift+F", Shortcuts.AimCamera.Shown(settings));
        Assert.All(Shortcuts.All, shortcut =>
        {
            Assert.Empty(shortcut.Clashes(settings));
            Assert.Equal(shortcut.Default, KeyChord.Read(shortcut.Default.ToString()));
        });
    }

    [Fact]
    public void Clashes_only_with_what_reads_its_keys_in_the_same_place()
    {
        var settings = new EditorSettings();
        Shortcuts.Rotate.Set(settings, new KeyChord(Key.W));
        Assert.Equal([Shortcuts.Move], Shortcuts.Rotate.Clashes(settings));
        Assert.Equal([Shortcuts.Rotate], Shortcuts.Move.Clashes(settings));

        // The files and the scene view never have the keys at once.
        Shortcuts.Preview.Set(settings, new KeyChord(Key.W));
        Assert.Empty(Shortcuts.Preview.Clashes(settings));

        // Two with no keys don't clash.
        Shortcuts.Rotate.Set(settings, null);
        Shortcuts.Move.Set(settings, null);
        Assert.Empty(Shortcuts.Rotate.Clashes(settings));
    }

    [Fact]
    public void Lets_Play_and_Stop_share_their_keys_but_not_with_a_third()
    {
        var settings = new EditorSettings();
        Shortcuts.Stop.Set(settings, new KeyChord(Key.F5));
        Assert.Empty(Shortcuts.Play.Clashes(settings));
        Assert.Empty(Shortcuts.Stop.Clashes(settings));

        Shortcuts.Rename.Set(settings, new KeyChord(Key.F5));
        Assert.Equal([Shortcuts.Rename], Shortcuts.Stop.Clashes(settings));
        Assert.Equal([Shortcuts.Play, Shortcuts.Stop], Shortcuts.Rename.Clashes(settings));
    }

    [Fact]
    public void Keeps_only_what_differs_from_the_usual_keys()
    {
        var settings = new EditorSettings();
        var setting = new ShortcutSetting(Shortcuts.Undo);
        Shortcuts.Undo.Set(settings, new KeyChord(Key.F8));
        Assert.Equal("F8", settings.Shortcuts["shortcuts.undo"]);
        Assert.False(setting.IsDefault(settings));

        Shortcuts.Undo.Set(settings, null);
        Assert.Null(Shortcuts.Undo.In(settings));

        Shortcuts.Undo.Set(settings, new KeyChord(Key.Z, Ctrl: true));
        Assert.Empty(settings.Shortcuts);
        Assert.True(setting.IsDefault(settings));
    }

    [Fact]
    public void Puts_right_a_file_edited_by_hand_and_keeps_what_another_version_wrote()
    {
        using var folder = new TempFolder();
        folder.WriteFile("EditorSettings.json", """{ "Shortcuts": { "shortcuts.undo": "Blue", "shortcuts.redo": "", "shortcuts.stop": "Ctrl+F6", "shortcuts.later": "F9" } }""");

        var values = new SettingsStore(new EditorMemory(new UserData(folder.Root)).Of<EditorSettings>("The settings")).Values;

        Assert.Equal("Ctrl+Z", Shortcuts.Undo.Shown(values));
        Assert.Null(Shortcuts.Redo.Shown(values));
        Assert.Equal("Ctrl+F6", Shortcuts.Stop.Shown(values));
        Assert.Equal(["shortcuts.later", "shortcuts.redo", "shortcuts.stop"], values.Shortcuts.Keys.Order());
    }

    [Fact]
    public void Has_its_usual_keys_when_the_file_has_null_for_them()
    {
        using var folder = new TempFolder();
        folder.WriteFile("EditorSettings.json", """{ "Shortcuts": null }""");

        var values = new SettingsStore(new EditorMemory(new UserData(folder.Root)).Of<EditorSettings>("The settings")).Values;

        Assert.Equal("Ctrl+Z", Shortcuts.Undo.Shown(values));
    }
}
