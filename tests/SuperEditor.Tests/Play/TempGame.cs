using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

/// <summary>
/// A project with a <c>launcher.json</c> and the files it names, in a folder of a test's own. Nothing in it is a real
/// game: <see cref="FakePrograms"/> stands in for the build and for the game.
/// </summary>
internal sealed class TempGame : TempFolder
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

    /// <summary>One whose game can be started in one scene, and says nothing of its usual start.</summary>
    public const string LauncherWithScene = """
        {
          "name": "Demo",
          "gameProject": "src/Demo/Demo.csproj",
          "engineFolder": "",
          "starts": { "scene": ["--fast", "--scene", "{scene}"] },
        }
        """;

    public TempGame(string launcher = Launcher)
    {
        WriteFile(GameProfile.FileName, launcher);
        WriteFile("src/Demo/Demo.csproj", "<Project />");
        WriteFile("src/Demo/Program.cs", "// the game");
        WriteFile("src/Lib/Lib.csproj", "<Project />");
        WriteFile("data/items.json", "{}");
        Programs = new FakePrograms();
        Play = Open();
    }

    public FakePrograms Programs { get; }

    /// <summary>The game as the editor has it when it's started on the project. ffmpeg counts as installed.</summary>
    public GamePlay Play { get; }

    public string StateFolder => Path.Combine(Root, "editor-state");

    public string Marker => Path.Combine(StateFolder, "Demo", "game-recording");

    /// <summary>The program a build makes.</summary>
    public string Exe => Play.Profile!.Exe(GameBuild.Configuration);

    /// <summary>The copy of it that's played.</summary>
    public string PlayedExe => Play.Profile!.PlayedExe;

    public string Path_(string relative) => Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Leaves the program a build would, where the profile says it's built.</summary>
    public void MakeExe() => WriteFile(Exe, "");

    /// <summary>The game as another start of the editor has it. A video is always named for the same moment.</summary>
    public GamePlay Open(bool ffmpeg = true)
    {
        var (profile, problem) = GameProfile.Read(Root);
        return new GamePlay(profile, problem, Programs, StateFolder, () => new DateTime(2026, 12, 22, 14, 3, 10), _ => ffmpeg);
    }

    /// <summary>Lets the game's own work go on until something is so, or fails after a few seconds.</summary>
    /// <param name="step">What moves the game on, such as a tick of the editor it's in. Without one it's updated by itself.</param>
    public static void Until(GamePlay play, Func<bool> done, string what, Action? step = null)
    {
        step ??= play.Update;
        var limit = DateTime.UtcNow.AddSeconds(10);
        for (step(); !done(); step())
        {
            Assert.True(DateTime.UtcNow < limit, $"Waited ten seconds for: {what}. The status is \"{play.Status}\".");
            Thread.Sleep(2);
        }
    }

    /// <summary>Presses Play and waits for the build to start.</summary>
    public FakeProgram StartBuild(GamePlay? play = null)
    {
        var game = play ?? Play;
        int before = Programs.Started.Count;
        game.Play();
        Until(game, () => Programs.Started.Count > before, "the build to start");
        return Programs.Last;
    }

    /// <summary>Presses Play and lets a build that succeeds finish, so the game is running.</summary>
    public FakeProgram PlayThroughBuild(GamePlay? play = null)
    {
        var game = play ?? Play;
        var build = StartBuild(game);
        Assert.Equal("dotnet", build.Command.FileName);
        MakeExe();
        build.Exit(0);
        Until(game, () => game.State == PlayState.Playing, "the game to start");
        return Programs.Last;
    }
}
