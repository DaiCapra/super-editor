using System.Text;
using SuperEditor.Checking;
using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

public class DefenderExclusionsTests
{
    [WindowsFact]
    public void Asks_windows_about_the_projects_folders_and_says_what_came_of_it()
    {
        using var game = new TempGame();
        using var check = new ContentCheck(game.Play, SceneSession.Start(game.Root));

        Assert.True(check.LeaveOutOfDefender(true).Ok);
        Assert.False(check.LeaveOutOfDefender(false).Ok); // It's still asking.
        var asked = game.Programs.Last;
        Assert.Equal("powershell.exe", asked.Command.FileName);
        Assert.Contains("-Verb RunAs", Encoding.Unicode.GetString(Convert.FromBase64String(asked.Command.Arguments[^1])));

        asked.Exit(1);
        check.Update();
        Assert.True(game.Play.Log.Lines[^1].Problem);
        Assert.StartsWith("Nothing about Defender was changed.", game.Play.Log.Lines[^1].Text);
    }

    [Fact]
    public void Writes_a_folder_so_that_nothing_in_its_name_is_run()
    {
        Assert.Equal("Remove-MpPreference -ExclusionPath 'C:\\it''s', 'D:\\b' -ErrorAction Stop", DefenderExclusions.Script([@"C:\it's", @"D:\b"], leaveOut: false));
    }
}
