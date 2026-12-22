using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

/// <summary>
/// A project with a <c>launcher.json</c> and the files it names, in a folder of a test's own. Nothing in it is a real
/// game: <see cref="FakePrograms"/> stands in for the build and for the game.
/// </summary>
internal sealed class TempGame : IDisposable
{
    public const string Launcher = """
        {
          // What the launcher and the editor read.
          "name": "Demo",
          "gameProject": "src/Demo/Demo.csproj",
          "libraryProjects": ["src/Lib/Lib.csproj"],
          "sourceFolders": ["data"],
          "sourceExcludes": ["data/downloads"],
          "engineFolder": "",
          "starts": { "normal": ["--menu"], "quickStart": ["--quick", "--seed", "7"] },
          "gameRecordFolder": "out/recordings",
        }
        """;

    private readonly TempProject _project = new();

    public TempGame(string launcher = Launcher)
    {
        Write(GameProfile.FileName, launcher);
        Write("src/Demo/Demo.csproj", "<Project />");
        Write("src/Demo/Program.cs", "// the game");
        Write("src/Lib/Lib.csproj", "<Project />");
        Write("data/items.json", "{}");
        Programs = new FakePrograms();
        Play = Open();
    }

    public string Root => _project.Root;

    public FakePrograms Programs { get; }

    /// <summary>The game as the editor has it when it's started on the project. ffmpeg counts as installed.</summary>
    public GamePlay Play { get; }

    /// <summary>The time a video started now is named for.</summary>
    public DateTime Now { get; set; } = new(2026, 12, 22, 14, 3, 10);

    public string StateFolder => Path.Combine(Root, "editor-state");

    public string Marker => Path.Combine(StateFolder, "Demo", "game-recording");

    public string Exe => Play.Profile!.Exe(GamePlay.Configuration);

    public string Path_(string relative) => Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Writes a file of the project, stamped later than it was, as an edit by hand would be.</summary>
    public void Write(string relative, string text)
    {
        string file = Path_(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var before = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : (DateTime?)null;
        File.WriteAllText(file, text);
        if (before is { } last && File.GetLastWriteTimeUtc(file) <= last)
        {
            File.SetLastWriteTimeUtc(file, last.AddSeconds(1));
        }
    }

    /// <summary>Leaves the program a build would, where the profile says it's built.</summary>
    public void MakeExe()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Exe)!);
        File.WriteAllText(Exe, "");
    }

    public GamePlay Open(bool ffmpeg = true)
    {
        var (profile, problem) = GameProfile.Read(Root);
        return new GamePlay(profile, problem, Programs, StateFolder, () => Now, _ => ffmpeg);
    }

    /// <summary>Lets the game's own work go on until something is so, or fails after a few seconds.</summary>
    public static void Until(GamePlay play, Func<bool> done, string what)
    {
        var limit = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            play.Update();
            if (done())
            {
                return;
            }

            Assert.True(DateTime.UtcNow < limit, $"Waited ten seconds for: {what}. The status is \"{play.Status}\".");
            Thread.Sleep(2);
        }
    }

    /// <summary>Presses Play and lets a build that succeeds finish, so the game is running.</summary>
    public FakeProgram PlayThroughBuild(GamePlay? play = null)
    {
        var game = play ?? Play;
        int before = Programs.Started.Count;
        game.Play();
        Until(game, () => Programs.Started.Count > before, "the build to start");
        var build = Programs.Last;
        Assert.Equal("dotnet", build.Command.FileName);
        MakeExe();
        build.Exit(0);
        Until(game, () => game.State == PlayState.Playing, "the game to start");
        return Programs.Last;
    }

    public void Dispose() => _project.Dispose();
}
