using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

public sealed class SourceStampTests : IDisposable
{
    private readonly TempGame _game = new();

    private string Stamp => string.Join('\n', SourceStamp.Files(_game.Play.Profile!).Select(file => $"{file.Key} {file.Value}").Order());

    public void Dispose() => _game.Dispose();

    [Fact]
    public void Stays_the_same_until_a_source_or_the_launcher_file_changes_or_a_source_comes_or_goes()
    {
        var stamps = new HashSet<string> { Stamp };
        Assert.False(stamps.Add(Stamp));

        _game.WriteFile("src/Demo/Program.cs", "// the game, changed");
        Assert.True(stamps.Add(Stamp));

        _game.WriteFile("src/Lib/New.cs", "// a library's new file");
        Assert.True(stamps.Add(Stamp));

        File.Delete(_game.Path_("data/items.json"));
        Assert.True(stamps.Add(Stamp));

        _game.WriteFile(GameProfile.FileName, TempGame.Launcher + "\n");
        Assert.True(stamps.Add(Stamp));
    }

    [Theory]
    [InlineData("src/Demo/bin/Debug/net10.0/Demo.dll")]
    [InlineData("src/Demo/obj/project.assets.json")]
    [InlineData("src/Lib/obj/Lib.dll")]
    [InlineData("data/downloads/pack.zip")]
    [InlineData("out/recordings/a.mp4")]
    [InlineData("data/.schemas/items.schema.json")]
    [InlineData("src/Demo/.super-editor/journal.jsonl")]
    public void Leaves_out_what_a_build_writes_what_the_project_says_no_build_reads_and_the_editors_own_folder(string file)
    {
        string before = Stamp;

        _game.WriteFile(file, "{}");

        Assert.Equal(before, Stamp);
    }

    [Fact]
    public void The_codes_stamp_changes_with_the_code_and_not_with_the_content()
    {
        string Code() => SourceStamp.OfCode(_game.Play.Profile!);
        string before = Code();
        _game.WriteFile("data/items.json", """{ "changed": true }""");
        _game.WriteFile("src/Demo/icon.png", "a picture");
        Assert.Equal(before, Code());

        _game.WriteFile("src/Lib/Lib.csproj", "<Project></Project>");
        string library = Code();
        _game.WriteFile("src/Demo/Program.cs", "// the game, changed");
        Assert.Equal(3, new HashSet<string> { before, library, Code() }.Count);
    }

    [Fact]
    public void Counts_a_file_once_when_one_folder_is_inside_another()
    {
        string folder = _game.Play.Profile!.GameFolder;

        string once = SourceStamp.Of(_game.Root, [folder], [], []);
        string twice = SourceStamp.Of(_game.Root, [folder, folder + Path.DirectorySeparatorChar, _game.Path_("src/Demo/missing")], [], []);

        Assert.Equal(once, twice);
    }
}
