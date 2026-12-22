namespace SuperEditor.Tests;

public class WindowFrameTests
{
    private static readonly WindowBounds Start = new(100, 50, 1100, 750);

    [Theory]
    [InlineData(WindowEdges.Right, 40, 25, 100, 50, 1140, 750)]
    [InlineData(WindowEdges.Left, 40, 25, 140, 50, 1100, 750)]
    [InlineData(WindowEdges.Top, 40, 25, 100, 75, 1100, 750)]
    [InlineData(WindowEdges.Bottom, 40, 25, 100, 50, 1100, 775)]
    [InlineData(WindowEdges.Bottom | WindowEdges.Right, -40, 25, 100, 50, 1060, 775)]
    [InlineData(WindowEdges.Top | WindowEdges.Left, -40, -25, 60, 25, 1100, 750)]
    [InlineData(WindowEdges.Top | WindowEdges.Right, 40, -25, 100, 25, 1140, 750)]
    [InlineData(WindowEdges.Bottom | WindowEdges.Left, 40, 25, 140, 50, 1100, 775)]
    public void Moves_only_the_edges_that_are_dragged(WindowEdges edges, int right, int down, int left, int top, int farRight, int bottom)
    {
        Assert.Equal(new WindowBounds(left, top, farRight, bottom), WindowFrame.Resized(Start, edges, right, down, 300, 200));
    }

    [Fact]
    public void Stops_at_the_smallest_size_and_keeps_the_other_side_where_it_was()
    {
        var fromRight = WindowFrame.Resized(Start, WindowEdges.Bottom | WindowEdges.Right, -5000, -5000, 300, 200);
        var fromLeft = WindowFrame.Resized(Start, WindowEdges.Top | WindowEdges.Left, 5000, 5000, 300, 200);

        Assert.Equal(new WindowBounds(100, 50, 400, 250), fromRight);
        Assert.Equal(new WindowBounds(800, 550, 1100, 750), fromLeft);
        Assert.Equal((300, 200), (fromLeft.Width, fromLeft.Height));
    }

    [Fact]
    public void Leaves_a_window_alone_when_nothing_is_dragged()
    {
        Assert.Equal(Start, WindowFrame.Resized(Start, WindowEdges.None, 40, 25, 300, 200));
    }

    /// <summary>The numbers are Windows' own for the parts of a window's frame, from HTLEFT to HTBOTTOMRIGHT.</summary>
    [Theory]
    [InlineData(10, WindowEdges.Left)]
    [InlineData(11, WindowEdges.Right)]
    [InlineData(12, WindowEdges.Top)]
    [InlineData(13, WindowEdges.Top | WindowEdges.Left)]
    [InlineData(14, WindowEdges.Top | WindowEdges.Right)]
    [InlineData(15, WindowEdges.Bottom)]
    [InlineData(16, WindowEdges.Bottom | WindowEdges.Left)]
    [InlineData(17, WindowEdges.Bottom | WindowEdges.Right)]
    [InlineData(1, WindowEdges.None)]
    [InlineData(2, WindowEdges.None)]
    [InlineData(9, WindowEdges.None)]
    public void Knows_which_edges_each_part_of_the_frame_moves(int hit, WindowEdges edges)
    {
        Assert.Equal(edges, WindowFrame.EdgesOf(hit));
    }
}
