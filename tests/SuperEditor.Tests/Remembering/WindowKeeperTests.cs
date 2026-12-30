using Super;
using SuperEditor.Remembering;

namespace SuperEditor.Tests.Remembering;

public sealed class WindowKeeperTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    /// <summary>A keeper as a run of the editor has it, on the same files each time.</summary>
    private WindowKeeper Run() => new(new EditorMemory(new UserData(_folder.Root)).Of<KeptWindow>("The window"));

    private static void Stay(WindowKeeper keeper, WindowBounds bounds, bool maximized = false, int ticks = 100)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            keeper.Follow(bounds, maximized);
        }
    }

    [Fact]
    public void Has_no_place_on_a_first_run()
    {
        var keeper = Run();

        Assert.Null(keeper.Bounds);
        Assert.False(keeper.Maximized);
    }

    [Fact]
    public void The_next_run_finds_where_the_window_stayed()
    {
        Stay(Run(), new WindowBounds(-1200, 40, 300, 900));

        Assert.Equal(new WindowBounds(-1200, 40, 300, 900), Run().Bounds);
    }

    [Fact]
    public void Keeps_nothing_while_the_window_is_still_moving()
    {
        var keeper = Run();
        for (int step = 0; step < 100; step++)
        {
            Stay(keeper, new WindowBounds(step, 0, step + 800, 600), ticks: 30);
        }

        Assert.Null(Run().Bounds);
    }

    [Fact]
    public void A_maximized_window_keeps_the_bounds_it_had_before()
    {
        var keeper = Run();
        Stay(keeper, new WindowBounds(10, 20, 1010, 720));
        Stay(keeper, new WindowBounds(-8, -8, 1928, 1048), maximized: true);

        var next = Run();
        Assert.True(next.Maximized);
        Assert.Equal(new WindowBounds(10, 20, 1010, 720), next.Bounds);
    }
}
