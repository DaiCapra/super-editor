using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

public class GameRecordingTests
{
    [Theory]
    [InlineData("2026-12-22_14-03-10.mp4")]
    [InlineData("2026-12-22_14-03-10-3.mp4", "2026-12-22_14-03-10.mp4", "2026-12-22_14-03-10-2.mp4")]
    public void Names_a_video_for_the_day_and_the_time_and_numbers_it_so_none_is_replaced(string expected, params string[] taken)
    {
        string[] there = [.. taken.Select(name => Path.Combine("recordings", name))];

        string video = GameRecording.VideoFile("recordings", new DateTime(2026, 12, 22, 14, 3, 10), there.Contains);

        Assert.Equal(Path.Combine("recordings", expected), video);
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
    public void Knows_when_the_game_ended_the_video_and_while_it_is_still_writing_one()
    {
        using var folder = new TempFolder();
        var recording = new GameRecording(Path.Combine(folder.Root, "state", "game-recording"));
        recording.Start(Path.Combine(folder.Root, "out", "a.mp4"));
        Assert.False(recording.VideoOpen);
        Assert.False(recording.EndedByGame);

        File.WriteAllText(recording.OpenFile, "");
        Assert.True(recording.VideoOpen);

        File.Delete(recording.Marker);
        Assert.True(recording.EndedByGame);

        // With no marker there, ending is still safe: it's what clears one left behind.
        recording.End();
        recording.End();
        Assert.False(recording.EndedByGame);
        Assert.Null(recording.Video);
    }
}
