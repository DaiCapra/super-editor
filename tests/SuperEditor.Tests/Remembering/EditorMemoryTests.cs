using Super;
using SuperEditor.Remembering;
using SuperEditor.SceneView;

namespace SuperEditor.Tests.Remembering;

public sealed class EditorMemoryTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    /// <summary>Something to remember, with what a first run has.</summary>
    public sealed class Corner
    {
        public string Name { get; set; } = "north";

        public int Visits { get; set; }
    }

    /// <summary>The corner as another run of the editor finds it.</summary>
    private Corner Kept() => new EditorMemory(new UserData(_folder.Root)).Of<Corner>("The corner").Value;

    [Fact]
    public void Starts_with_the_defaults_and_writes_nothing()
    {
        var memory = new EditorMemory(new UserData(_folder.Root));

        var corner = memory.Of<Corner>("The corner");

        Assert.Equal(("north", 0, 0), (corner.Value.Name, corner.Value.Visits, corner.Revision));
        Assert.Same(corner, memory.Of<Corner>("The corner"));
        Assert.False(File.Exists(Path.Combine(_folder.Root, "Corner.json")));
    }

    [Fact]
    public void Keeps_a_change_for_the_next_run_as_it_is_made()
    {
        var corner = new EditorMemory(new UserData(_folder.Root)).Of<Corner>("The corner");

        corner.Change(kept => kept.Name = "south");

        Assert.Equal(1, corner.Revision);
        Assert.Equal("south", Kept().Name);
    }

    [Fact]
    public void Saves_only_what_changed()
    {
        var memory = new EditorMemory(new UserData(_folder.Root));
        memory.Of<KeptDrawing>("The drawing");

        memory.Of<Corner>("The corner").Change(kept => kept.Visits = 3);

        Assert.True(File.Exists(Path.Combine(_folder.Root, "Corner.json")));
        Assert.False(File.Exists(Path.Combine(_folder.Root, "KeptDrawing.json")));
    }

    [Fact]
    public void Says_a_save_that_fails_once_and_saves_with_the_next_change_when_it_can_again()
    {
        // A file where the folder should be, so there's nowhere to save to.
        string own = _folder.WriteFile("own", "");
        var errors = new StringWriter();
        var corner = new EditorMemory(new UserData(own), errors).Of<Corner>("The corner");

        corner.Change(kept => kept.Visits = 1);
        corner.Change(kept => kept.Visits = 2);
        Assert.StartsWith("The corner couldn't be saved: ", errors.ToString());
        Assert.Single(errors.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));

        File.Delete(own);
        corner.Change(kept => kept.Name = "east");
        var kept = new EditorMemory(new UserData(own)).Of<Corner>("The corner").Value;
        Assert.Equal(("east", 2), (kept.Name, kept.Visits));
    }

    [Fact]
    public void Lasts_only_as_long_as_the_run_with_nowhere_to_keep_it()
    {
        var corner = new Remembered<Corner>();

        corner.Change(kept => kept.Visits = 2);

        Assert.Equal((2, 1), (corner.Value.Visits, corner.Revision));
    }
}
