namespace SuperEditor.Play;

/// <summary>
/// The video a running game records of itself, asked for the way the launcher asks: a marker file names the video,
/// the game records for as long as that file is there, and finishes the video when the file goes. The game is told
/// where the marker is through <see cref="EnvironmentVariable"/> when it starts.
/// </summary>
/// <param name="marker">The marker file's path.</param>
public sealed class GameRecording(string marker)
{
    /// <summary>The variable a game reads the marker's path from.</summary>
    public const string EnvironmentVariable = "SUPER_LAUNCHER_RECORD_FILE";

    public const int FramesPerSecond = 60;

    /// <summary>What Windows won't have in a file's name, which is the most any system refuses.</summary>
    private const string Refused = "\"<>|:*?\\/";

    public string Marker { get; } = marker;

    /// <summary>The video being recorded, or null.</summary>
    public string? Video { get; private set; }

    /// <summary>
    /// A second file the game keeps beside the marker for as long as it has a video open, so whoever stops the game
    /// can wait for the video to be whole.
    /// </summary>
    public string OpenFile => Marker + ".open";

    /// <summary>Whether the game is still writing a video.</summary>
    public bool VideoOpen => File.Exists(OpenFile);

    /// <summary>
    /// Whether the game ended the video by itself, which it says by taking the marker away. Super ends a video when
    /// the game's window changes size.
    /// </summary>
    public bool EndedByGame => Video is not null && !File.Exists(Marker);

    /// <summary>Asks the game for a video at the size of its window.</summary>
    public void Start(string video)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(video)!);
        Directory.CreateDirectory(Path.GetDirectoryName(Marker)!);

        // The video, its frame rate and the height it's scaled to, where 0 keeps the window's.
        File.WriteAllText(Marker, $"{video}\n{FramesPerSecond}\n0");
        Video = video;
    }

    /// <summary>Takes the marker away, which ends the video. With none being recorded it clears a marker left behind.</summary>
    public void End()
    {
        Video = null;
        try
        {
            File.Delete(Marker);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The game may be reading it this instant. It reads again a moment later and finds it gone or not; either
            // way no new video starts, as nothing names one.
        }
    }

    /// <summary>
    /// Where a video started now goes: named for the day and the time, and numbered when that name is taken, so one
    /// recording never replaces another.
    /// </summary>
    public static string VideoFile(string folder, DateTime now, Func<string, bool> exists)
    {
        string name = $"{now:yyyy-MM-dd}_{now:HH-mm-ss}";
        string path = Path.Combine(folder, name + ".mp4");
        for (int number = 2; exists(path); number++)
        {
            path = Path.Combine(folder, $"{name}-{number}.mp4");
        }

        return path;
    }

    /// <summary>A name with everything a file's name can't hold replaced, for the folder a project's marker is kept in.</summary>
    public static string FileName(string name)
    {
        string kept = string.Concat(name.Select(letter => letter < ' ' || Refused.Contains(letter) ? '-' : letter)).Trim(' ', '.');
        return kept.Length > 0 ? kept : "game";
    }
}
