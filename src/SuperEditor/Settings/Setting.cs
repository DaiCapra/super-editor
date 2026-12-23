using System.Globalization;

namespace SuperEditor.Settings;

/// <summary>
/// One thing a person can change about the editor: what it's called, what it does, and how to read and write it in
/// <see cref="EditorSettings"/>. Which kind it is says what it's changed with.
/// </summary>
/// <param name="Id">A name for it that never changes, such as <c>camera.field-of-view</c>.</param>
/// <param name="Label">What the window calls it.</param>
/// <param name="Description">One sentence that says what it does.</param>
public abstract record Setting(string Id, string Label, string Description)
{
    /// <summary>Other words people know it by, so a search finds it by those too.</summary>
    public IReadOnlyList<string> Keywords { get; init; } = [];

    /// <summary>The editor as it is before anyone changes it, which is where each setting's own default is read from.</summary>
    private protected static EditorSettings Defaults { get; } = new();

    /// <summary>Whether it's as the editor has it before anyone changes it.</summary>
    public abstract bool IsDefault(EditorSettings settings);

    /// <summary>Puts it back as the editor has it before anyone changes it.</summary>
    public abstract void Reset(EditorSettings settings);
}

/// <summary>A setting with the kind of value it has, and how to read and write that.</summary>
public abstract record Setting<T>(string Id, string Label, string Description, Func<EditorSettings, T> Get, Action<EditorSettings, T> Set)
    : Setting(Id, Label, Description)
    where T : IEquatable<T>
{
    /// <summary>What it is before anyone changes it.</summary>
    public T Default => Get(Defaults);

    public override bool IsDefault(EditorSettings settings) => Get(settings).Equals(Default);

    public override void Reset(EditorSettings settings) => Set(settings, Default);
}

/// <summary>A setting that's on or off.</summary>
public sealed record ToggleSetting(string Id, string Label, string Description, Func<EditorSettings, bool> Get, Action<EditorSettings, bool> Set)
    : Setting<bool>(Id, Label, Description, Get, Set);

/// <summary>A setting that's a number anywhere in a range, which a slider moves through in steps.</summary>
/// <param name="Unit">What a value has after it beside its slider, such as <c>×</c> or <c>°</c>.</param>
public sealed record NumberSetting(
    string Id,
    string Label,
    string Description,
    Func<EditorSettings, float> Get,
    Action<EditorSettings, float> Set,
    float Min,
    float Max,
    float Step,
    string Unit) : Setting<float>(Id, Label, Description, Get, Set)
{
    /// <summary>How a value reads beside its slider, such as <c>1.5×</c> or <c>50°</c>.</summary>
    public string Format(float value) => value.ToString("0.##", CultureInfo.InvariantCulture) + Unit;
}

/// <summary>One of the values a <see cref="ChoiceSetting"/> can have, and what it's called.</summary>
public sealed record SettingChoice(string Label, float Value);

/// <summary>A setting that's a number out of a short list, for when only some values are worth having.</summary>
public sealed record ChoiceSetting(
    string Id,
    string Label,
    string Description,
    Func<EditorSettings, float> Get,
    Action<EditorSettings, float> Set,
    IReadOnlyList<SettingChoice> Choices) : Setting<float>(Id, Label, Description, Get, Set);

/// <summary>Settings that belong together, under a title of their own on their page.</summary>
public sealed record SettingsSection(string Title, IReadOnlyList<Setting> Items);

/// <summary>What one tab of the settings window shows.</summary>
/// <param name="Id">A name for it that never changes, such as <c>scene-view</c>.</param>
public sealed record SettingsPage(string Id, string Title, IReadOnlyList<SettingsSection> Sections)
{
    /// <summary>Every setting on the page, in the order it shows them.</summary>
    public IEnumerable<Setting> Items => Sections.SelectMany(section => section.Items);
}
