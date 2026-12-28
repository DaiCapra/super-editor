using Super.Ui;
using SuperEditor.Keyboard;

namespace SuperEditor.Settings;

/// <summary>
/// The keys of a shortcut. A click has it wait for new ones, which <see cref="SettingsWindowRunner"/> takes, and
/// meanwhile a button beside it takes the keys away. Another click leaves them as they were.
/// </summary>
internal sealed record ShortcutControl(SettingsStore Store, SettingsWindowState State, Shortcut Shortcut) : UiView
{
    private const float Height = 24f;

    /// <summary>Wide enough that the keys of most shortcuts line up.</summary>
    private const float Narrowest = 96f;

    protected override UiView Build()
    {
        bool listening = Use(() => State.Listening == Shortcut.Id);
        string? keys = Use(() => Shortcut.In(Store.Values))?.ToString();
        var theme = Environment.Theme;
        var colors = theme.Colors;
        string shown = listening ? "Press keys…" : keys ?? "None";
        return new HStack(VerticalAlignment.Center, 6f)
        {
            listening && keys is not null
                ? new Button("Remove", Remove) { Style = ButtonStyle.Ghost }.Id(SettingsWindow.NoKeysId(Shortcut.Id))
                : null,
            EditorLook.Clickable(
                look => new Text(shown)
                    .FontSize(12f)
                    .Foreground(listening || keys is not null ? colors.Foreground : colors.MutedForeground)
                    .LineLimit(1)
                    .Padding(10f, 0f)
                    .Frame(minWidth: Narrowest, minHeight: Height)
                    .Background(look.Hovered ? colors.Hover : colors.Raised)
                    .Border(1f, listening ? colors.Primary : colors.Border)
                    .CornerRadius(theme.RadiusSmall),
                () => State.Listen(listening ? null : Shortcut.Id))
            .Semantics(UiRole.Button, Shortcut.Label, shown)
            .Id(SettingsWindow.KeysId(Shortcut.Id)),
        };
    }

    private void Remove()
    {
        Store.Change(settings => Shortcut.Set(settings, null));
        State.Listen(null);
    }
}

/// <summary>What's wrong with a shortcut's keys: what else they do, or why the ones that were pressed can't be used. It's nothing when they're fine.</summary>
internal sealed record ShortcutNote(SettingsStore Store, SettingsWindowState State, Shortcut Shortcut) : UiView
{
    protected override UiView Build()
    {
        string? refusal = Use(() => State.Listening == Shortcut.Id ? State.Refusal : null);
        Use(() => Store.Revision);
        string others = string.Join(", ", Shortcut.Clashes(Store.Values).Select(other => other.Label));
        string? said = refusal ?? (others.Length > 0 ? $"Also the keys of: {others}" : null);
        return said is null
            ? new Spacer().Frame(0f, 0f)
            : new Text(said).FontSize(12f).Foreground(Environment.Theme.Colors.Warning).Id(SettingsWindow.KeysNoteId(Shortcut.Id));
    }
}
