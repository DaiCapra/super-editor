using Super.Ui;

namespace SuperEditor.Settings;

/// <summary>One page's settings under its title, each section on a panel of its own.</summary>
internal sealed record SettingsWindowPage(SettingsStore Store, SettingsPage Page) : UiView
{
    protected override UiView Build()
    {
        var page = new VStack(HorizontalAlignment.Leading, 18f)
        {
            new Text(Page.Title).TextStyle(TextStyle.Title3),
        };
        foreach (var section in Page.Sections)
        {
            page.Add(new SettingsWindowGroup(Store, section.Title, section.Items));
        }

        return page;
    }
}

/// <summary>What a search found on every page, under the title of the page each setting is on, or that it found nothing.</summary>
internal sealed record SettingsWindowResults(SettingsStore Store, string Query, IReadOnlyList<SettingsMatch> Matches) : UiView
{
    protected override UiView Build()
    {
        if (Matches.Count == 0)
        {
            return Note($"No settings match “{Query}”.").Id("settings-empty");
        }

        var results = new VStack(HorizontalAlignment.Leading, 18f)
        {
            Note(Matches.Count == 1 ? $"1 setting matches “{Query}”" : $"{Matches.Count} settings match “{Query}”").Id("settings-found"),
        };
        foreach (var page in Matches.GroupBy(match => match.Page))
        {
            results.Add(new SettingsWindowGroup(Store, page.Key.Title, [.. page.Select(match => match.Setting)]));
        }

        return results;
    }

    /// <summary>A quiet line of text. A search can be any length, so it's cut before it pushes the settings away.</summary>
    private static UiView Note(string text) => new Text(text).FontSize(13f).Foreground(Tone.Muted).LineLimit(2);
}

/// <summary>Settings that belong together, as rows on a panel with a line between them, under a title.</summary>
internal sealed record SettingsWindowGroup(SettingsStore Store, string Title, IReadOnlyList<Setting> Items) : UiView
{
    protected override UiView Build()
    {
        var theme = Environment.Theme;
        var rows = new VStack(HorizontalAlignment.Leading, 0f);
        for (int i = 0; i < Items.Count; i++)
        {
            rows.Add(i > 0 ? new Divider() : null);
            rows.Add(new SettingsWindowRow(Store, Items[i]).Id(SettingsWindow.RowId(Items[i].Id)));
        }

        return new VStack(HorizontalAlignment.Leading, 6f)
        {
            new Text(Title).FontSize(12f).Weight(FontWeight.SemiBold).Foreground(Tone.Muted),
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
internal sealed record SettingsWindowRow(SettingsStore Store, Setting Setting) : UiView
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
            new Text(Setting.Description).FontSize(12f).Foreground(Tone.Muted),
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
        var options = choice.Choices.Select(option => new PickerOption<float>(option.Label, option.Value)).ToArray();
        return new Picker<float>(choice.Label, choice.Get(Store.Values), options, next => Store.Change(values => choice.Set(values, next)))
        {
            Style = PickerStyle.Menu,
        };
    }
}
