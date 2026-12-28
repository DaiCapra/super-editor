namespace SuperEditor.Tests;

public class TitleBarTests
{
    /// <summary>Windows is told where the buttons are from fixed sizes, so those must match where they're drawn.</summary>
    [WindowsFact]
    public void Finds_each_button_where_it_is_drawn()
    {
        using var run = Editor.Start();
        float width = run.ScreenSize.X;

        foreach (var (id, part) in new[]
        {
            (TitleBar.PanelsPlaceId, TitleBarPart.Panels),
            ("open-settings", TitleBarPart.Settings),
            ("minimize", TitleBarPart.Minimize),
            ("maximize", TitleBarPart.Maximize),
            ("close", TitleBarPart.Close),
        })
        {
            var frame = run.FrameOf(id);
            Assert.Equal(part, TitleBar.PartAt(frame.X + 1f, frame.Y + 1f, width));
            Assert.Equal(part, TitleBar.PartAt(frame.Right - 1f, frame.Bottom - 1f, width));
            Assert.NotEqual(part, TitleBar.PartAt(frame.X - 1f, frame.Y + 1f, width));
        }
    }

    [Fact]
    public void Moves_the_window_from_its_empty_part_and_not_from_below_it()
    {
        Assert.Equal(TitleBarPart.Handle, TitleBar.PartAt(400f, 10f, 1600f));
        Assert.Equal(TitleBarPart.None, TitleBar.PartAt(400f, 36f, 1600f));
        Assert.Equal(TitleBarPart.None, TitleBar.PartAt(1590f, 36f, 1600f));
    }
}
