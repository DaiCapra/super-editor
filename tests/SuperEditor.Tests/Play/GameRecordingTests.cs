using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

public class GameRecordingTests
{
    private static readonly DateTime Now = new(2026, 12, 22, 14, 3, 10);

    [Fact]
    public void Names_a_video_for_the_day_and_the_time()
    {
        string video = GameRecording.VideoFile("recordings", Now, _ => false);

        Assert.Equal(Path.Combine("recordings", "2026-12-22_14-03-10.mp4"), video);
    }

    [Fact]
    public void Numbers_a_video_whose_name_is_taken_so_none_is_replaced()
    {
        var taken = new HashSet<string>
        {
            Path.Combine("recordings", "2026-12-22_14-03-10.mp4"),
            Path.Combine("recordings", "2026-12-22_14-03-10-2.mp4"),
        };

        Assert.Equal(Path.Combine("recordings", "2026-12-22_14-03-10-3.mp4"), GameRecording.VideoFile("recordings", Now, taken.Contains));
    }

    [Theory]
    [InlineData("Trains", "Trains")]
    [InlineData("Who? Me: <yes>", "Who- Me- -yes-")]
    [InlineData("a/b\\c", "a-b-c")]
    [InlineData(" . ", "game")]
    public void Makes_a_folder_name_of_a_games_name(string name, string expected)
    {
        Assert.Equal(expected, GameRecording.FileName(name));
    }

    [Fact]
    public void Asks_for_a_video_with_a_marker_and_ends_it_by_taking_the_marker_away()
    {
        using var project = new TempProject();
        var recording = new GameRecording(Path.Combine(project.Root, "state", "game-recording"));
        string video = Path.Combine(project.Root, "out", "a.mp4");

        recording.Start(video);

        // The video, its frame rate, and 0 for the height of the game's window: what a game reads from the marker.
        Assert.Equal([video, "60", "0"], File.ReadAllLines(recording.Marker));
        Assert.True(Directory.Exists(Path.GetDirectoryName(video)));
        Assert.Equal(video, recording.Video);
        Assert.False(recording.EndedByGame);

        recording.End();

        Assert.False(File.Exists(recording.Marker));
        Assert.Null(recording.Video);
    }

    [Fact]
    public void Knows_when_the_game_ended_the_video_and_while_it_is_still_writing_one()
    {
        using var project = new TempProject();
        var recording = new GameRecording(Path.Combine(project.Root, "state", "game-recording"));
        recording.Start(Path.Combine(project.Root, "out", "a.mp4"));
        Assert.False(recording.VideoOpen);

        File.WriteAllText(recording.OpenFile, "");
        Assert.True(recording.VideoOpen);

        File.Delete(recording.Marker);
        Assert.True(recording.EndedByGame);

        // With no marker there, ending is still safe: it's what clears one left behind.
        recording.End();
        recording.End();
        Assert.False(recording.EndedByGame);
    }
}
