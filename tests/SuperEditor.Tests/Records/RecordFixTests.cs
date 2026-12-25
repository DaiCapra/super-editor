using System.Text;
using SuperEditor.Play;
using SuperEditor.Tests.Commands;
using SuperEditor.Tests.Play;

namespace SuperEditor.Tests.Records;

/// <summary>The button beside a problem in a record's form, after a check in which the game printed what each test says.</summary>
public class RecordFixTests
{
    private const string Power = "items/axe.json:9: chopPower must be from 4 to 10";
    private const string FixPower = "    fix: set items/axe chopPower 4";

    private readonly FakePrograms _programs = new();

    [Fact]
    public void A_problem_has_the_button_beside_it_when_the_game_knows_a_fix()
    {
        using var host = Checked(
            Power + ", as anything less takes a player the whole night",
            FixPower,
            "items/axe.json:10: weight is a lot for an axe",
            "items/axe.json:12: tags[1] is no tag",
            "    fix: set items/axe tags [\"wood\"]");

        var problem = host.Run.FrameOf("refused:chopPower");
        var button = host.Run.FrameOf("fix:chopPower");
        Assert.True(button.X >= problem.X + problem.Width && button.X + button.Width <= host.Run.ScreenSize.X);
        Assert.Equal(problem.Y, button.Y);
        Assert.True(host.Has("refused:weight"));
        Assert.False(host.Has("fix:weight"));

        // A field that's folded away has its problem on the row of what it's in, and the button with it.
        Assert.True(host.Has("fix:tags[1]"));
        host.Click("fold:tags");
        host.Click("fix:tags");
        Assert.Contains("\"tags\": [\"wood\"]", host.Text("axe"));
    }

    [Fact]
    public void A_click_fixes_it_as_one_command_and_has_the_content_checked_again()
    {
        using var host = Checked(Power, FixPower);
        string before = host.Text("axe");

        host.Click("fix:chopPower");
        Assert.Equal(before.Replace("\"chopPower\": 3", "\"chopPower\": 4"), host.Text("axe"));
        Assert.Equal("4", host.Value("chopPower"));
        Assert.Equal(3, StartedAfterAWhile(host));
        Assert.False(host.Has("refused:chopPower"));

        host.Undo();
        Assert.Equal(before, host.Text("axe"));
        Assert.False(host.Game.Commands.Run("undo").Ok);
    }

    [Fact]
    public void A_fix_that_is_refused_says_why_and_leaves_the_problem()
    {
        using var host = Checked(Power, "    fix: set items/axe sharpness 4");
        string before = host.Text("axe");

        host.Click("fix:chopPower");

        Assert.Contains(host.Run.ShownText, shown => shown.Text.StartsWith("items/axe has no field sharpness."));
        Assert.True(host.Shows("chopPower must be from 4 to 10"));
        Assert.True(host.Has("fix:chopPower"));
        Assert.Equal(2, StartedAfterAWhile(host));
        Assert.Equal(before, host.Text("axe"));
    }

    [Fact]
    public void An_edit_that_came_to_nothing_has_no_fix()
    {
        using var host = Checked(Power, FixPower);

        host.Enter("chopPower", "2.5");
        Assert.True(host.Shows("2.5 isn't a whole number."));
        Assert.False(host.Has("fix:chopPower"));

        host.Enter("weight", "2");
        Assert.True(host.Has("fix:chopPower"));
    }

    [Fact]
    public void A_problem_that_no_field_shows_has_the_button_too()
    {
        using var host = Checked("items/axe.json:4: foo is not a field of Item", "items/axe.json:1: A tool can't be this heavy", "    fix: set items/axe weight 2");
        Assert.False(host.Has("record-fix:0"));

        host.Click("record-fix:1");

        Assert.Contains("\"weight\": 2,", host.Text("axe"));
        Assert.Equal(3, StartedAfterAWhile(host));
    }

    /// <summary>The editor on the axe's form after a check. What stands in for the game printed this.</summary>
    private RecordHost Checked(params string[] printed)
    {
        var project = CommandProject.Sample();
        var play = GamePlay.For(project.Root, _programs, Path.Combine(project.Root, "editor-state"));
        var host = new RecordHost(project, Editor.Start(project.Open(), play));
        void Until(Func<bool> done, string what) => TempGame.Until(play, done, what, () => host.Run.Ticks(1));

        host.Game.Commands.Run("check");
        Until(() => _programs.Started.Count == 1, "the build to start");
        string exe = project.WriteFile(play.Profile!.Exe(GameBuild.Configuration), "");
        File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(exe)!, "Super.dll"), Encoding.Unicode.GetBytes("--check-content"));
        _programs.Last.Exit(0);
        Until(() => _programs.Started.Count == 2, "the game to start");
        foreach (string line in printed)
        {
            _programs.Last.Say(line);
        }

        _programs.Last.Exit(1);
        Until(() => !host.Game.Check.Running, "the check to end");
        host.Reveal("items/axe");
        return host;
    }

    /// <summary>How many programs were started, once there was time for one more check to begin.</summary>
    private int StartedAfterAWhile(RecordHost host)
    {
        for (int i = 0; i < 50; i++)
        {
            host.Run.Ticks(1);
            Thread.Sleep(2);
        }

        return _programs.Started.Count;
    }
}
