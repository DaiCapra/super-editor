using Super.Ui;

namespace SuperEditor.Settings;

/// <summary>Settings that belong together, as rows on a panel with a line between them, under a title.</summary>
internal sealed record SettingsWindowGroup(SettingsStore Store, SettingsWindowState State, SettingsSection Section) : UiView
{
    protected override UiView Build()
    {
        var theme = Environment.Theme;
        var rows = new VStack(HorizontalAlignment.Leading, 0f);
        for (int i = 0; i < Section.Items.Count; i++)
        {
            var setting = Section.Items[i];
            rows.Add(i > 0 ? new Divider() : null);
            rows.Add(new SettingsWindowRow(Store, State, setting).Id(SettingsWindow.RowId(setting.Id)));
        }

        return new VStack(HorizontalAlignment.Leading, 6f)
        {
            EditorLook.Title(Section.Title),
            rows
                .Background(theme.Colors.Surface)
                .Border(1f, theme.Colors.Border)
                .CornerRadius(theme.Radius),
        };
    }
}

/// <summary>
/// One setting: its label with the control that changes it at the end of the line, and under them what it does. The
/// control shows the stored value and every change goes straight to the store, so the editor follows a slider as it
/// moves. A right click anywhere on the row, the control included, puts the setting back as it was to begin with.
/// </summary>
internal sealed record SettingsWindowRow(SettingsStore Store, SettingsWindowState State, Setting Setting) : UiView
{
    private const float SliderWidth = 180f;
    private const float ShortestSlider = 90f;

    /// <summary>The room a slider's value has, enough for the longest one, so the slider doesn't move as it changes.</summary>
    private const float ValueWidth = 44f;

    protected override UiView Build()
    {
        Use(() => Store.Revision);
        return new VStack(HorizontalAlignment.Leading, 2f)
        {
            Line().Frame(maxWidth: UiExtensions.Infinity, minHeight: Environment.Metrics.Height),
            EditorLook.Note(Setting.Description),
            Setting is ShortcutSetting shortcut ? new ShortcutNote(Store, State, shortcut.Shortcut) : null,
        }
        .Padding(6f, 14f, 9f, 14f)
        .Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)
        .OnRightClick(() => Store.Reset(Setting));
    }

    /// <summary>The label and the control. A toggle draws its own label, so a click on that turns it on and off too.</summary>
    private UiView Line() => Setting switch
    {
        ToggleSetting toggle => new Toggle(toggle.Label, toggle.Get(Store.Values), on => Store.Change(values => toggle.Set(values, on))),
        NumberSetting number => Labelled(Number(number)),
        ChoiceSetting choice => Labelled(Choice(choice)),
        ProfileSetting profile => Labelled(Profile(profile)),
        ShortcutSetting shortcut => Labelled(new ShortcutControl(Store, State, shortcut.Shortcut)),
        _ => throw new InvalidOperationException($"The settings window has no control for a {Setting.GetType().Name}."),
    };

    private UiView Labelled(UiView control) => new HStack(VerticalAlignment.Center, 8f)
    {
        new Text(Setting.Label).FontSize(Environment.Metrics.FontSize).LineLimit(1).LayoutPriority(1f),
        new Spacer(),
        control,
    };

    private UiView Number(NumberSetting number)
    {
        float value = number.Get(Store.Values);
        return new HStack(VerticalAlignment.Center, 4f)
        {
            new Slider(value, next => Store.Change(values => number.Set(values, next)), number.Min, number.Max)
            {
                Step = number.Step,
                Label = number.Label,
            }
            .Frame(minWidth: ShortestSlider, maxWidth: SliderWidth),
            new Text(number.Format(value))
                .FontSize(12f)
                .Foreground(Tone.Muted)
                .MonospacedDigit()
                .LineLimit(1)
                .Frame(minWidth: ValueWidth, alignment: Alignment.Trailing),
        };
    }

    private UiView Choice(ChoiceSetting choice)
    {
        var options = choice.Choices.Select(value => new PickerOption<float>(ChoiceSetting.Format(value), value)).ToArray();
        return new Picker<float>(choice.Label, choice.Get(Store.Values), options, next => Store.Change(values => choice.Set(values, next)))
        {
            Style = PickerStyle.Menu,
        };
    }

    /// <summary>The profiles to pick from. Custom is only there while it's what the settings are, and picking it changes nothing.</summary>
    private UiView Profile(ProfileSetting setting)
    {
        string now = PictureProfile.Of(Store.Values)?.Name ?? PictureProfile.Custom;
        var options = PictureProfile.All.Select(profile => profile.Name)
            .Concat(now == PictureProfile.Custom ? [now] : [])
            .Select(name => new PickerOption<string>(name, name))
            .ToArray();
        return new Picker<string>(setting.Label, now, options, next =>
        {
            if (PictureProfile.All.FirstOrDefault(profile => profile.Name == next) is { } picked)
            {
                Store.Change(picked.Apply);
            }
        })
        {
            Style = PickerStyle.Menu,
        };
    }
}
