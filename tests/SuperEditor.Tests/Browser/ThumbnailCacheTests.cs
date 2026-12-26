using SuperEditor.Browser;
using SuperEditor.Commands;

namespace SuperEditor.Tests.Browser;

public class ThumbnailCacheTests
{
    private static ThumbnailPixels Picture(byte shade, int side = 4) => new(side, side, [.. Enumerable.Repeat(shade, side * side * 4)]);

    private static string Folder(TempProject project) => Path.Combine(project.Root, StateFolder.Name);

    private static string FileOf(TempProject project, string key) => Path.Combine(Folder(project), ThumbnailCache.Name, key);

    [Fact]
    public void Gives_back_what_it_was_given_and_leaves_nothing_else()
    {
        using var project = new TempProject();
        var cache = new ThumbnailCache(new ProjectFolder(project.Root));
        Assert.Null(cache.Read("one"));

        cache.Write("one", new ThumbnailPixels(2, 1, [1, 2, 3, 4, 5, 6, 7, 8]));

        var kept = new ThumbnailCache(new ProjectFolder(project.Root)).Read("one");
        Assert.Equal((2, 1), (kept!.Width, kept.Height));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], kept.Rgba);
        Assert.Equal(["one"], Directory.EnumerateFiles(Path.Combine(Folder(project), ThumbnailCache.Name)).Select(Path.GetFileName));
        Assert.Equal([".super-editor", "content"], Directory.EnumerateFileSystemEntries(project.Root).Select(Path.GetFileName).Order());
    }

    [Fact]
    public void The_folder_it_makes_first_is_left_out_of_git_and_a_command_still_locks_the_project()
    {
        using var project = new TempProject();
        new ThumbnailCache(new ProjectFolder(project.Root)).Write("one", Picture(1));
        Assert.Equal("*\n", File.ReadAllText(Path.Combine(Folder(project), ".gitignore")));

        using (new StateFolder(new ProjectFolder(project.Root)).Lock())
        {
            Assert.Equal("*\n", File.ReadAllText(Path.Combine(Folder(project), ".gitignore")));
        }
    }

    [Fact]
    public void Commands_and_pictures_that_make_the_folder_at_once_get_along()
    {
        for (int i = 0; i < 30; i++)
        {
            using var project = new TempProject();
            var folder = new ProjectFolder(project.Root);
            using var start = new Barrier(3);
            void Pictures()
            {
                start.SignalAndWait();
                new ThumbnailCache(folder).Write("one", Picture(1));
            }

            void Command()
            {
                start.SignalAndWait();
                new StateFolder(folder).Lock().Dispose();
            }

            Parallel.Invoke(Pictures, Command, Pictures);

            Assert.Equal("*\n", File.ReadAllText(Path.Combine(Folder(project), ".gitignore")));
            Assert.Equal([".super-editor", "content"], Directory.EnumerateFileSystemEntries(project.Root).Select(Path.GetFileName).Order());
        }
    }

    [Fact]
    public void Nowhere_to_write_is_no_error()
    {
        using var project = new TempProject();
        project.WriteFile(StateFolder.Name, "a file in the folder's place");
        var cache = new ThumbnailCache(new ProjectFolder(project.Root));

        cache.Write("one", Picture(1));

        Assert.Null(cache.Read("one"));
        Assert.Equal([".super-editor", "content"], Directory.EnumerateFileSystemEntries(project.Root).Select(Path.GetFileName).Order());
        new ThumbnailCache(new ProjectFolder(Path.Combine(project.Root, "gone"))).Write("one", Picture(1));
        Assert.False(Directory.Exists(Path.Combine(project.Root, "gone")));
    }

    [Fact]
    public void Lets_go_of_what_was_not_used_for_longest_when_it_is_too_big()
    {
        using var project = new TempProject();
        var folder = new ProjectFolder(project.Root);
        var first = new ThumbnailCache(folder);
        string[] keys = ["old", "used", "new"];
        for (int i = 0; i < keys.Length; i++)
        {
            first.Write(keys[i], Picture((byte)i));
            File.SetLastWriteTimeUtc(FileOf(project, keys[i]), DateTime.UtcNow.AddDays(i - 10));
        }

        // Being used counts, however long ago it was made.
        Assert.NotNull(first.Read("old"));
        Assert.True(DateTime.UtcNow - File.GetLastWriteTimeUtc(FileOf(project, "old")) < TimeSpan.FromHours(1));

        long most = new FileInfo(FileOf(project, "old")).Length + new FileInfo(FileOf(project, "new")).Length;
        new ThumbnailCache(folder, most).Read("old");

        Assert.Equal(["new", "old"], Directory.EnumerateFiles(Path.Combine(Folder(project), ThumbnailCache.Name)).Select(Path.GetFileName).Order());
    }
}
