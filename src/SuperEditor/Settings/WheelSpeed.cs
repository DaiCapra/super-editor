using Super.Ui;

namespace SuperEditor.Settings;

/// <summary>
/// Makes one notch of the wheel scroll every list in <paramref name="Content"/> as far as the scroll speed says. It's a
/// view of its own so the editor's interface can stay the same views every frame, and only this one reads the setting.
/// </summary>
internal sealed record WheelSpeed(SettingsStore Store, UiView Content) : UiView
{
    protected override UiView Build()
    {
        float speed = Use(() => Store.Values.ScrollSpeed);
        return Content.WheelStep(UiEnvironment.DefaultWheelStep * speed);
    }
}
