using System.Collections.Concurrent;
using SuperEditor.Logging;
using SuperEditor.Play;
using SuperEditor.Tasks;

namespace SuperEditor.Plugins;

/// <summary>
/// Builds the field editors a project has of its own, when they've never been built or their code is newer than what was
/// built. It runs beside the editor, which goes on with its own editors, or the project's older ones, until it's done.
/// </summary>
public sealed class FieldPluginBuild(GamePlay play)
{
    /// <summary>What the build writes, which comes on another thread and goes to the log from <see cref="Update"/>.</summary>
    private readonly ConcurrentQueue<string> _lines = new();

    private IRunningProgram? _running;
    private BackgroundTask? _task;

    /// <summary>
    /// Whether the project has field editors whose assembly isn't there, or is older than a file of their project. A
    /// project that can't be looked through counts as built.
    /// </summary>
    public static bool IsStale(GameProfile? profile)
    {
        if (profile?.FieldEditorAssembly(GameBuild.Configuration) is not { } built || !File.Exists(profile.FieldEditorProject))
        {
            return false;
        }

        try
        {
            var folder = new DirectoryInfo(Path.GetDirectoryName(profile.FieldEditorProject!)!);
            var made = File.GetLastWriteTimeUtc(built);
            return !File.Exists(built) || Sources(folder).Any(file => file.LastWriteTimeUtc > made);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Starts the build when it's needed, and says whether it did. A build that can't be started says why in the log.</summary>
    public bool Start()
    {
        if (_running is not null || play.Profile is not { } profile || !IsStale(profile))
        {
            return false;
        }

        string project = profile.FromRoot(profile.FieldEditorProject!);
        try
        {
            _running = play.Programs.Start(
                new ProgramCommand("dotnet", ["build", profile.FieldEditorProject!, "-c", GameBuild.Configuration, "-nologo", "-v:q"], profile.Root, new Dictionary<string, string?>()),
                _lines.Enqueue);
        }
        catch (ProgramNotStarted problem)
        {
            play.Log.Add(LogKind.Editor, $"The field editors of {project} weren't built, as dotnet didn't start: {problem.Message}", problem: true);
            return false;
        }

        play.Log.Add(LogKind.Editor, $"Building the field editors of {project}…");
        _task = play.Tasks.Begin("Building the field editors", project);
        return true;
    }

    /// <summary>Says once that a build has ended, well or not, which is when the editors are loaded again.</summary>
    public bool Update()
    {
        while (_lines.TryDequeue(out string? line))
        {
            play.Log.Add(LogKind.Build, line);
        }

        if (_running is not { HasExited: true } ended)
        {
            return false;
        }

        _running = null;
        play.Tasks.End(_task!, ended.ExitCode == 0 ? TaskOutcome.Done : TaskOutcome.Failed);
        string project = play.Profile!.FromRoot(play.Profile.FieldEditorProject!);
        play.Log.Add(LogKind.Editor, ended.ExitCode == 0 ? $"Built the field editors of {project}." : $"The field editors of {project} didn't build.", problem: ended.ExitCode != 0);
        return true;
    }

    /// <summary>The code and project files of a project, without what a build leaves behind.</summary>
    private static IEnumerable<FileInfo> Sources(DirectoryInfo folder) => folder
        .EnumerateFiles()
        .Where(file => file.Extension is ".cs" or ".csproj" or ".props" or ".targets")
        .Concat(folder.EnumerateDirectories().Where(inner => inner.Name is not ("bin" or "obj")).SelectMany(Sources));
}
