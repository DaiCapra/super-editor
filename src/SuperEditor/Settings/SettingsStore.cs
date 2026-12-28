using SuperEditor.Keyboard;
using SuperEditor.Remembering;

namespace SuperEditor.Settings;

/// <summary>
/// The settings the editor runs with. Everything that changes them goes through <see cref="Change"/>, so what shows
/// them knows to look again.
/// </summary>
/// <param name="kept">
/// The settings as they're remembered between runs. They may come from a file edited by hand, so any that a setting
/// can't have is put right first. Without it they're the defaults, and nothing is kept.
/// </param>
public sealed class SettingsStore(Remembered<EditorSettings>? kept = null)
{
    private readonly Remembered<EditorSettings> _kept = Tidied(kept ?? new Remembered<EditorSettings>());

    /// <summary>The settings as they stand. It's the same object for as long as the store lives, so it's safe to hold on to.</summary>
    public EditorSettings Values => _kept.Value;

    /// <summary>Rises with every change, so what shows the settings knows to look again.</summary>
    public int Revision => _kept.Revision;

    /// <summary>Changes the settings. They count at once, and are kept for the next run.</summary>
    public void Change(Action<EditorSettings> change) => _kept.Change(change);

    /// <summary>
    /// Puts one setting back as the editor has it before anyone changes it. For one that's already so, nothing changes
    /// and nothing is saved.
    /// </summary>
    public void Reset(Setting setting)
    {
        if (!setting.IsDefault(Values))
        {
            Change(setting.Reset);
        }
    }

    /// <summary>Puts every number where its setting allows it, and leaves the ones that already are. Shortcuts with no such keys go back to theirs.</summary>
    private static Remembered<EditorSettings> Tidied(Remembered<EditorSettings> kept)
    {
        var values = kept.Value;
        foreach (var setting in SettingsCatalog.All.OfType<Setting<float>>())
        {
            float value = float.IsFinite(setting.Get(values)) ? setting.Get(values) : setting.Default;
            setting.Set(values, setting switch
            {
                NumberSetting number => Math.Clamp(value, number.Min, number.Max),
                ChoiceSetting choice => choice.Choices.MinBy(option => MathF.Abs(option - value)),
                _ => value,
            });
        }

        // A shortcut whose keys can't be read has its usual ones. One that isn't known may be another version's, so it stays.
        values.Shortcuts ??= [];
        foreach (var shortcut in Shortcuts.All)
        {
            if (values.Shortcuts.TryGetValue(shortcut.Id, out string? keys) && keys != "" && KeyChord.Read(keys) is null)
            {
                values.Shortcuts.Remove(shortcut.Id);
            }
        }

        return kept;
    }
}
