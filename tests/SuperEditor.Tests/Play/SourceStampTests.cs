using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

public class SourceStampTests
{
    private static string Stamp(TempGame game) => SourceStamp.Of(game.Play.Profile!);

    [Fact]
    public void Stays_the_same_until_a_source_changes_comes_or_goes()
    {
        using var game = new TempGame();
        string first = Stamp(game);
        Assert.Equal(first, Stamp(game));

        game.WriteFile("src/Demo/Program.cs", "// the game, changed");
        string edited = Stamp(game);
        Assert.NotEqual(first, edited);

        game.WriteFile("src/Lib/New.cs", "// a library's new file");
        string added = Stamp(game);
        Assert.NotEqual(edited, added);

        File.Delete(game.Path_("data/items.json"));
        Assert.NotEqual(added, Stamp(game));
    }

    [Fact]
    public void Changes_with_the_launcher_file_itself()
    {
        using var game = new TempGame();
        string first = Stamp(game);

        game.WriteFile(GameProfile.FileName, TempGame.Launcher + "\n");

        Assert.NotEqual(first, Stamp(game));
    }

    [Fact]
    public void Leaves_out_what_a_build_writes_and_the_folders_the_project_says_no_build_reads()
    {
        using var game = new TempGame();
        string first = Stamp(game);

        game.WriteFile("src/Demo/bin/Debug/net10.0/Demo.dll", "built");
        game.WriteFile("src/Demo/obj/project.assets.json", "{}");
        game.WriteFile("src/Lib/obj/Lib.dll", "built");
        game.WriteFile("data/downloads/pack.zip", "a pack nobody builds from");
        game.WriteFile("out/recordings/a.mp4", "a video");

        Assert.Equal(first, Stamp(game));
    }

    [Fact]
    public void Leaves_out_the_editors_own_folder_so_a_command_does_not_make_the_next_play_build()
    {
        using var game = new TempGame();
        string first = Stamp(game);

        game.WriteFile("src/Demo/.super-editor/journal.jsonl", "{}");

        Assert.Equal(first, Stamp(game));
    }

    [Fact]
    public void Counts_a_file_once_when_one_folder_is_inside_another()
    {
        using var game = new TempGame();
        var profile = game.Play.Profile!;

        string once = SourceStamp.Of(game.Root, [profile.GameFolder], [], []);
        string twice = SourceStamp.Of(game.Root, [profile.GameFolder, profile.GameFolder + Path.DirectorySeparatorChar, game.Path_("src/Demo/missing")], [], []);

        Assert.Equal(once, twice);
    }
}
