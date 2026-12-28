using System.Globalization;
using SuperEditor.Keyboard;

namespace SuperEditor.Settings;

/// <summary>
/// One thing a person can change about the editor: what it's called, what it does, and how to read and write it in
/// <see cref="EditorSettings"/>. Which kind it is says what it's changed with.
/// </summary>
/// <param name="Id">A name for it that never changes, such as <c>camera.field-of-view</c>.</param>
/// <param name="Label">What the window calls it.</param>
/// <param name="Description">One sentence that says what it does.</param>
/// <param name="Keywords">Other words people know it by, so a search finds it by those too.</param>
public abstract record Setting(string Id, string Label, string Description, IReadOnlyList<string> Keywords)
{
    /// <summary>Whether it's as the editor has it before anyone changes it.</summary>
    public abstract bool IsDefault(EditorSettings settings);

    /// <summary>Puts it back as the editor has it before anyone changes it.</summary>
    public abstract void Reset(EditorSettings settings);
}

/// <summary>A setting with the kind of value it has, and how to read and write that.</summary>
public abstract record Setting<T>(
    string Id,
    string Label,
    string Description,
    IReadOnlyList<string> Keywords,
    Func<EditorSettings, T> Get,
    Action<EditorSettings, T> Set) : Setting(Id, Label, Description, Keywords)
    where T : IEquatable<T>
{
    /// <summary>What it is before anyone changes it.</summary>
    public T Default { get; } = Get(new EditorSettings());

    public override bool IsDefault(EditorSettings settings) => Get(settings).Equals(Default);

    public override void Reset(EditorSettings settings) => Set(settings, Default);
}

/// <summary>A setting that's on or off.</summary>
public sealed record ToggleSetting(
    string Id,
    string Label,
    string Description,
    IReadOnlyList<string> Keywords,
    Func<EditorSettings, bool> Get,
    Action<EditorSettings, bool> Set) : Setting<bool>(Id, Label, Description, Keywords, Get, Set);

/// <summary>A setting that's a number anywhere in a range, which a slider moves through in steps.</summary>
/// <param name="Unit">What a value has after it beside its slider, such as <c>×</c> or <c>°</c>.</param>
public sealed record NumberSetting(
    string Id,
    string Label,
    string Description,
    IReadOnlyList<string> Keywords,
    Func<EditorSettings, float> Get,
    Action<EditorSettings, float> Set,
    float Min,
    float Max,
    float Step,
    string Unit) : Setting<float>(Id, Label, Description, Keywords, Get, Set)
{
    /// <summary>How a value reads beside its slider, such as <c>1.5×</c> or <c>50°</c>.</summary>
    public string Format(float value) => value.ToString("0.##", CultureInfo.InvariantCulture) + Unit;
}

/// <summary>A setting that's a number out of a short list, for when only some values are worth having.</summary>
public sealed record ChoiceSetting(
    string Id,
    string Label,
    string Description,
    IReadOnlyList<string> Keywords,
    Func<EditorSettings, float> Get,
    Action<EditorSettings, float> Set,
    IReadOnlyList<float> Choices) : Setting<float>(Id, Label, Description, Keywords, Get, Set)
{
    /// <summary>How a value reads in the list, such as <c>150%</c>.</summary>
    public static string Format(float value) => value.ToString("0%", CultureInfo.InvariantCulture);
}

/// <summary>
/// The picture's profile, which is picked by name and writes several other settings. It has no value of its own, and is
/// <see cref="PictureProfile.Custom"/> while those settings match no profile.
/// </summary>
public sealed record ProfileSetting(string Id, string Label, string Description, IReadOnlyList<string> Keywords)
    : Setting(Id, Label, Description, Keywords)
{
    public override bool IsDefault(EditorSettings settings) => PictureProfile.Default.Matches(settings);

    public override void Reset(EditorSettings settings) => PictureProfile.Default.Apply(settings);
}

/// <summary>A setting that's the keys of a shortcut, which are pressed to change it.</summary>
public sealed record ShortcutSetting(Shortcut Shortcut)
    : Setting(Shortcut.Id, Shortcut.Label, Shortcut.Description, [.. Shortcut.Keywords, Shortcut.Default.ToString(), "key", "hotkey", "binding"])
{
    public override bool IsDefault(EditorSettings settings) => !settings.Shortcuts.ContainsKey(Id);

    public override void Reset(EditorSettings settings) => settings.Shortcuts.Remove(Id);
}

/// <summary>Settings that belong together, under a title of their own on their page.</summary>
public sealed record SettingsSection(string Title, IReadOnlyList<Setting> Items);

/// <summary>What one tab of the settings window shows.</summary>
/// <param name="Id">A name for it that never changes, such as <c>scene-view</c>.</param>
public sealed record SettingsPage(string Id, string Title, IReadOnlyList<SettingsSection> Sections)
{
    /// <summary>Every setting on the page, in the order it shows them.</summary>
    public IEnumerable<Setting> Items => Sections.SelectMany(section => section.Items);
}
