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

    [Fact]
    public void Leaves_a_file_alone_that_is_as_it_was()
    {
        _folder.WriteFile("build/Demo.dll", "one");
        Copy();
        using var held = new FileStream(At("run/Demo.dll"), FileMode.Open, FileAccess.Read, FileShare.Read);

        Copy();
    }
}
