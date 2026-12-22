namespace SuperEditor.Tests;

public class TitleBarTests
{
    /// <summary>Windows is told where the buttons are from fixed sizes, so those must match where they're drawn.</summary>
    [WindowsTheory]
    [InlineData("open-settings", TitleBarPart.Settings)]
    [InlineData("minimize", TitleBarPart.Minimize)]
    [InlineData("maximize", TitleBarPart.Maximize)]
    [InlineData("close", TitleBarPart.Close)]
    public void Finds_each_button_where_it_is_drawn(string id, TitleBarPart part)
    {
        using var run = Editor.Start();

        var frame = run.FrameOf(id);
        float width = run.ScreenSize.X;

        Assert.Equal(part, TitleBar.PartAt(frame.X + 1f, frame.Y + 1f, width));
        Assert.Equal(part, TitleBar.PartAt(frame.X + frame.Width - 1f, frame.Y + frame.Height - 1f, width));
        Assert.NotEqual(part, TitleBar.PartAt(frame.X - 1f, frame.Y + 1f, width));
    }

    [Fact]
    public void Moves_the_window_from_its_empty_part_and_not_from_below_it()
    {
        Assert.Equal(TitleBarPart.Handle, TitleBar.PartAt(400f, 10f, 1600f));
        Assert.Equal(TitleBarPart.None, TitleBar.PartAt(400f, 36f, 1600f));
        Assert.Equal(TitleBarPart.None, TitleBar.PartAt(1590f, 36f, 1600f));
    }
}

/// <summary>A theory about the title bar's buttons, which only Windows has.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class WindowsTheoryAttribute : TheoryAttribute
{
    public WindowsTheoryAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip = "Only Windows has the title bar's buttons.";
        }
    }
}
