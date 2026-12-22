using Super;

namespace SuperEditor.Settings;

/// <summary>
/// The settings the editor runs with. Everything that changes them goes through <see cref="Change"/>, so what shows
/// them knows to look again. Changing and saving are apart, as a slider changes a value many times on its way.
/// </summary>
public sealed class SettingsStore
{
    private readonly Action? _save;

    /// <summary>
    /// Holds <paramref name="values"/>, or the defaults without any, and keeps them with <paramref name="save"/>. The
    /// values may come from a file edited by hand, so any that a setting can't have is put right first.
    /// </summary>
    public SettingsStore(EditorSettings? values = null, Action? save = null)
    {
        Values = values ?? new EditorSettings();
        _save = save;
        Tidy(Values);
    }

    /// <summary>The store for the settings kept in the person's own folder, which it saves back there.</summary>
    public static SettingsStore From(UserData userData) => new(userData.Get<EditorSettings>(), userData.Save<EditorSettings>);

    /// <summary>The settings as they stand. It's the same object for as long as the store lives, so it's safe to hold on to.</summary>
    public EditorSettings Values { get; }

    /// <summary>Rises with every change, so what shows the settings knows to look again.</summary>
    public int Revision { get; private set; }

    /// <summary>Whether anything changed since the last save.</summary>
    public bool Unsaved { get; private set; }

    /// <summary>Changes the settings. They count at once, and are kept for the next run by <see cref="Save"/>.</summary>
    public void Change(Action<EditorSettings> change)
    {
        change(Values);
        Revision++;
        Unsaved = true;
    }

    /// <summary>
    /// Puts one setting back as the editor has it before anyone changes it. For one that's already so, nothing changes
    /// and there's nothing new to save.
    /// </summary>
    public void Reset(Setting setting)
    {
        if (!setting.IsDefault(Values))
        {
            Change(setting.Reset);
        }
    }

    /// <summary>Keeps the settings for the next run. It does nothing when nothing changed, so it's cheap to call often.</summary>
    public void Save()
    {
        if (!Unsaved)
        {
            return;
        }

        // A save that throws leaves them unsaved, so the next one tries again.
        _save?.Invoke();
        Unsaved = false;
    }

    /// <summary>Puts every number where its setting allows it, and leaves the ones that already are.</summary>
    private static void Tidy(EditorSettings values)
    {
        var defaults = new EditorSettings();
        foreach (var setting in SettingsCatalog.All)
        {
            switch (setting)
            {
                case NumberSetting number:
                    number.Set(values, Math.Clamp(FiniteOr(number.Get(values), number.Get(defaults)), number.Min, number.Max));
                    break;
                case ChoiceSetting choice:
                    float value = FiniteOr(choice.Get(values), choice.Get(defaults));
                    choice.Set(values, choice.Choices.MinBy(option => MathF.Abs(option.Value - value))!.Value);
                    break;
            }
        }
    }

    private static float FiniteOr(float value, float fallback) => float.IsFinite(value) ? value : fallback;
}
