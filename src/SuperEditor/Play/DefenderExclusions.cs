using System.Text;
using SuperEditor.Commands;
using SuperEditor.Logging;

namespace SuperEditor.Play;

/// <summary>
/// Has Windows Defender leave out the folders a build of the game reads and writes, or look at them again: the project,
/// the engine and the packages. Defender otherwise looks at every file as a build opens it. Only an administrator may
/// change that, so Windows asks, and nothing changes when the answer is no.
/// </summary>
public sealed class DefenderExclusions(GamePlay play)
{
    private IRunningProgram? _running;
    private bool _leaveOut;

    public bool Running => _running is not null;

    /// <summary>What came of the last change, or null while there has been none.</summary>
    public CommandResult? Answer { get; private set; }

    public CommandResult Change(bool leaveOut)
    {
        if (!OperatingSystem.IsWindows())
        {
            return new CommandResult(false, "Only Windows has Defender.");
        }

        if (play.Profile is not { } profile)
        {
            return new CommandResult(false, play.Unavailable!);
        }

        if (Running)
        {
            return new CommandResult(false, "Windows is still asking about the last change.");
        }

        var folders = Folders(profile);
        try
        {
            _running = play.Programs.Start(new ProgramCommand("powershell.exe", ["-NoProfile", "-NonInteractive", "-EncodedCommand", Encoded(Elevated(Script(folders, leaveOut)))], profile.Root, new Dictionary<string, string?>()), _ => { });
        }
        catch (ProgramNotStarted exception)
        {
            return new CommandResult(false, $"PowerShell didn't start: {exception.Message}");
        }

        _leaveOut = leaveOut;
        return new CommandResult(true, $"Windows asks whether Defender may {(leaveOut ? "leave out" : "look at")} {string.Join(", ", folders)}.");
    }

    /// <summary>Says once in the log what came of it.</summary>
    public void Update()
    {
        if (_running is not { HasExited: true } ended)
        {
            return;
        }

        _running = null;
        Answer = ended.ExitCode == 0
            ? new CommandResult(true, _leaveOut ? "Defender leaves the build's folders out." : "Defender looks at the build's folders again.")
            : new CommandResult(false, "Nothing about Defender was changed. Windows was told no, or Defender is managed by someone else.");
        play.Log.Add(LogKind.Editor, Answer.Text, problem: !Answer.Ok);
    }

    public static IReadOnlyList<string> Folders(GameProfile profile)
    {
        string packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES") is { Length: > 0 } own
            ? own
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        return [.. new[] { profile.Root, profile.EngineFolder, packages }.OfType<string>().Select(Path.GetFullPath).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    public static string Script(IEnumerable<string> folders, bool leaveOut) =>
        $"{(leaveOut ? "Add" : "Remove")}-MpPreference -ExclusionPath {string.Join(", ", folders.Select(folder => $"'{folder.Replace("'", "''")}'"))} -ErrorAction Stop";

    /// <summary>A script that runs another as an administrator and ends as that did.</summary>
    private static string Elevated(string script) =>
        "$ErrorActionPreference = 'Stop'; $asked = Start-Process powershell.exe -Verb RunAs -WindowStyle Hidden -Wait -PassThru "
        + $"-ArgumentList '-NoProfile', '-NonInteractive', '-EncodedCommand', '{Encoded(script)}'; exit $asked.ExitCode";

    private static string Encoded(string script) => Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
}
