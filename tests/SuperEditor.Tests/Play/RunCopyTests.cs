using System.Runtime.InteropServices;
using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

public sealed class RunCopyTests : IDisposable
{
    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    private string At(string name) => Path.Combine(_folder.Root, name);

    private void Copy() => RunCopy.Update(At("build"), At("run"));

    [Fact]
    public void Has_what_the_build_has_and_keeps_what_the_game_wrote_there()
    {
        _folder.WriteFile("build/Demo.dll", "one");
        _folder.WriteFile("build/shaders/old.spv", "old");
        _folder.WriteFile("build/settings.json", "shipped");
        Copy();
        Assert.Equal("one", File.ReadAllText(At("run/Demo.dll")));

        _folder.WriteFile("run/saves/first.json", "a save");
        _folder.WriteFile("run/settings.json", "changed by the game");
        _folder.WriteFile("build/Demo.dll", "second");
        File.Delete(At("build/shaders/old.spv"));
        Copy();

        Assert.Equal("second", File.ReadAllText(At("run/Demo.dll")));
        Assert.False(File.Exists(At("run/shaders/old.spv")));
        Assert.Equal("a save", File.ReadAllText(At("run/saves/first.json")));
        Assert.Equal("changed by the game", File.ReadAllText(At("run/settings.json")));
    }

    [Fact]
    public void Puts_back_content_that_the_game_cooked_into_its_copy_while_it_ran()
    {
        _folder.WriteFile("build/content/content.manifest", "built");
        Copy();
        _folder.WriteFile("run/content/content.manifest", "cooked since");
        Copy();

        Assert.Equal("built", File.ReadAllText(At("run/content/content.manifest")));
    }

    /// <summary>The cook gives a file it has in its cache another name in the build and in the copy, and no file of its own.</summary>
    [Fact]
    public void Copies_a_file_that_the_build_and_the_copy_have_in_common()
    {
        _folder.WriteFile("build/Demo.dll", "one");
        Copy();
        _folder.WriteFile("cache/02729c", "a scene");
        Link("cache/02729c", "run/content/objects/02729c");
        Link("cache/02729c", "build/content/objects/02729c");

        Copy();

        Assert.Equal("a scene", File.ReadAllText(At("run/content/objects/02729c")));
        Assert.Equal("a scene", File.ReadAllText(At("cache/02729c")));
    }

    [Fact]
    public void Leaves_what_else_has_the_file_it_replaces_as_it_was()
    {
        _folder.WriteFile("cache/scene", "cooked since");
        Link("cache/scene", "run/content/scene");
        _folder.WriteFile("build/content/scene", "built");

        Copy();

        Assert.Equal("built", File.ReadAllText(At("run/content/scene")));
        Assert.Equal("cooked since", File.ReadAllText(At("cache/scene")));
    }

    private void Link(string from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(At(to))!);
        Assert.True(OperatingSystem.IsWindows() ? CreateHardLinkW(At(to), At(from), 0) : LinkFile(At(from), At(to)) == 0);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool CreateHardLinkW(string link, string existing, nint security);

    [DllImport("libc", EntryPoint = "link")]
    private static extern int LinkFile([MarshalAs(UnmanagedType.LPUTF8Str)] string existing, [MarshalAs(UnmanagedType.LPUTF8Str)] string link);

    [Fact]
    public void Leaves_a_file_alone_that_is_as_it_was()
    {
        _folder.WriteFile("build/Demo.dll", "one");
        Copy();
        using var held = new FileStream(At("run/Demo.dll"), FileMode.Open, FileAccess.Read, FileShare.Read);

        Copy();
    }
}
