using Super;
using Super.Testing;
using SuperEditor.SceneView;

namespace SuperEditor.Tests.Remembering;

/// <summary>What the editor has remembered when it's started again on the same folder of the person's own.</summary>
public sealed class RememberedInEditorTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private HeadlessRun<EditorGame> Start() => Editor.Start(userData: new UserData(_folder.Root));

    [Fact]
    public void Starts_shaded_with_the_log_put_away_the_first_time()
    {
        using var run = Start();

        Assert.Equal(DrawMode.Shaded, run.Game.Viewport.Drawing.Mode);
        Assert.False(run.Game.Panels.BottomOpen);
    }

    [Fact]
    public void Draws_the_scene_the_way_the_last_run_left_it()
    {
        using (var run = Start())
        {
            run.Game.Viewport.Drawing.Mode = DrawMode.Unlit;
            }

        using var next = Start();
        Assert.Equal(DrawMode.Unlit, next.Game.Viewport.Drawing.Mode);
    }

    [Fact]
    public void Shows_the_log_when_the_last_run_left_it_open()
    {
        using (var run = Start())
        {
            run.Game.Panels.ToggleLog();
        }

        using var next = Start();
        Assert.True(next.Game.Panels.LogOpen);
    }
}
