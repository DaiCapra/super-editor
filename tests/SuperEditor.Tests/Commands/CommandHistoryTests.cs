using SuperEditor.Commands;

namespace SuperEditor.Tests.Commands;

public class CommandHistoryTests
{
    private const string MoveTo1 = "scene set crypt door transform.position [1, 0, 0]";
    private const string MoveTo2 = "scene set crypt door transform.position [2, 0, 0]";
    private const string MoveTo3 = "scene set crypt door transform.position [3, 0, 0]";
    private const string Lock = "scene set crypt door opens-with \"key\"";
    private const string Position = "entities.door.transform.position in content/scenes/crypt.json";

    private static string PositionOf(TempProject project, string entity = "door") =>
        project.Open().Scene!.Find(entity)!.Components["transform"].GetProperty("position").GetRawText();

    private static void ByHand(TempProject project, string from, string to)
    {
        string text = File.ReadAllText(project.FileOf("crypt"));
        Assert.Contains(from, text);
        project.Write("crypt", text.Replace(from, to));
    }

    [Fact]
    public void An_editor_started_later_undoes_and_redoes_what_an_earlier_one_did()
    {
        using var project = CommandProject.Sample();
        project.Commands().Does(MoveTo1);
        project.Commands().Does(MoveTo2);

        Assert.Equal($"Took back {MoveTo2}.", project.Commands().Does("undo").Text);
        Assert.Equal("[1, 0, 0]", PositionOf(project));
        Assert.Equal($"Took back {MoveTo1}.", project.Commands().Does("undo").Text);
        Assert.Equal("[0, 0, 4.5]", PositionOf(project));
        Assert.Equal("There's no command by daniel to undo.", project.Commands().Refuses("undo"));

        Assert.Equal($"Did again {MoveTo1}.", project.Commands().Does("redo").Text);
        Assert.Equal($"Did again {MoveTo2}.", project.Commands().Does("redo").Text);
        Assert.Equal("[2, 0, 0]", PositionOf(project));
        Assert.Equal("There's no undone command by daniel to do again.", project.Commands().Refuses("redo"));
    }

    [Fact]
    public void Two_editors_open_at_once_share_one_history()
    {
        using var project = CommandProject.Sample();
        var one = project.Commands();
        var other = project.Commands();

        one.Does(MoveTo1);
        other.Does("undo");
        one.Does("redo");

        Assert.Equal("[1, 0, 0]", PositionOf(project));
        Assert.Equal(3, project.Journal().Length);
    }

    [Fact]
    public void Undo_takes_back_the_callers_own_last_command_and_not_the_last_one_anyone_ran()
    {
        using var project = CommandProject.Sample();
        project.Commands("daniel").Does(MoveTo1);
        project.Commands("claude").Does(Lock);

        Assert.Equal($"Took back {MoveTo1}.", project.Commands("daniel").Does("undo").Text);

        Assert.Equal("[0, 0, 4.5]", PositionOf(project));
        Assert.Equal("\"key\"", project.Open().Scene!.Find("door")!.Components["opens-with"].GetRawText());
        Assert.Equal("There's no command by daniel to undo.", project.Commands("daniel").Refuses("undo"));
        Assert.Equal($"Took back {Lock}.", project.Commands("claude").Does("undo").Text);
    }

    [Fact]
    public void Undo_refuses_a_value_that_was_changed_by_hand_and_leaves_the_file_alone()
    {
        using var project = CommandProject.Sample();
        project.Commands().Does(MoveTo1);
        ByHand(project, "[1, 0, 0]", "[1, 5, 0]");
        var before = project.Files(withState: true);

        Assert.Equal($"Can't undo {MoveTo1}: {Position} was changed since, outside the editor.", project.Commands().Refuses("undo"));

        Assert.Equal(before, project.Files(withState: true));
    }

    [Fact]
    public void Undo_goes_ahead_when_something_else_in_the_file_was_changed_by_hand_and_keeps_that()
    {
        using var project = CommandProject.Sample();
        project.Commands().Does(MoveTo1);
        ByHand(project, "\"opens-with\": \"lever\"", "\"opens-with\": \"spell\"");

        project.Commands().Does("undo");

        Assert.Equal("[0, 0, 4.5]", PositionOf(project));
        Assert.Contains("\"spell\"", File.ReadAllText(project.FileOf("crypt")));
    }

    [Fact]
    public void Undo_goes_ahead_when_the_value_is_only_written_another_way()
    {
        using var project = CommandProject.Sample();
        project.Commands().Does(MoveTo1);
        ByHand(project, "[1, 0, 0]", "[1.0,0,0]");

        project.Commands().Does("undo");

        Assert.Equal("[0, 0, 4.5]", PositionOf(project));
    }

    [Fact]
    public void Undo_refuses_a_value_another_author_has_changed_since_and_says_who()
    {
        using var project = CommandProject.Sample();
        project.Commands("daniel").Does(MoveTo1);
        project.Commands("claude").Does(MoveTo2);
        var before = project.Files(withState: true);

        Assert.Equal($"Can't undo {MoveTo1}: {Position} was changed since, by claude with {MoveTo2}.", project.Commands("daniel").Refuses("undo"));
        Assert.Equal(before, project.Files(withState: true));

        // With claude's change taken back, the value is daniel's again.
        project.Commands("claude").Does("undo");
        project.Commands("daniel").Does("undo");
        Assert.Equal("[0, 0, 4.5]", PositionOf(project));
    }

    [Fact]
    public void Undo_says_who_changed_a_value_inside_the_one_it_would_put_back()
    {
        using var project = CommandProject.Sample();
        project.Commands("daniel").Does("scene set crypt door transform {\"position\": [1, 0, 0]}");
        project.Commands("claude").Does("scene set crypt door transform.scale 2");

        Assert.Equal(
            "Can't undo scene set crypt door transform {\"position\": [1, 0, 0]}: entities.door.transform in content/scenes/crypt.json was changed since, by claude with scene set crypt door transform.scale 2.",
            project.Commands("daniel").Refuses("undo"));
    }

    [Fact]
    public void Undo_blames_nobody_for_a_change_made_by_hand_after_another_author()
    {
        using var project = CommandProject.Sample();
        project.Commands("daniel").Does(MoveTo1);
        project.Commands("claude").Does(MoveTo2);
        ByHand(project, "[2, 0, 0]", "[2, 9, 0]");

        Assert.EndsWith("was changed since, outside the editor.", project.Commands("daniel").Refuses("undo"));
    }

    [Fact]
    public void Undo_makes_no_second_entity_when_the_one_it_removed_a_value_from_was_renamed()
    {
        using var project = CommandProject.Sample();
        project.Commands().Does("scene unset crypt door opens-with");
        ByHand(project, "\"door\": {", "\"gate\": {");
        var before = project.Files();

        Assert.EndsWith("was changed since, outside the editor.", project.Commands().Refuses("undo"));
        Assert.Equal(before, project.Files());
    }

    [Fact]
    public void Redo_refuses_a_value_that_is_no_longer_what_it_was_before()
    {
        using var project = CommandProject.Sample();
        project.Commands("daniel").Does(MoveTo1);
        project.Commands("daniel").Does("undo");
        project.Commands("claude").Does(MoveTo2);

        Assert.Equal($"Can't redo {MoveTo1}: {Position} was changed since, by claude with {MoveTo2}.", project.Commands("daniel").Refuses("redo"));
        Assert.Equal("[2, 0, 0]", PositionOf(project));

        ByHand(project, "[2, 0, 0]", "[7, 0, 0]");
        Assert.EndsWith("was changed since, outside the editor.", project.Commands("daniel").Refuses("redo"));
        Assert.Equal("[7, 0, 0]", PositionOf(project));
    }

    [Fact]
    public void Redo_says_who_undid_the_value_it_starts_from()
    {
        using var project = CommandProject.Sample();
        project.Commands("claude").Does(MoveTo2);
        project.Commands("daniel").Does(MoveTo1);
        project.Commands("daniel").Does("undo");
        project.Commands("claude").Does("undo");

        Assert.Equal($"Can't redo {MoveTo1}: {Position} was changed since, by claude with undo.", project.Commands("daniel").Refuses("redo"));
    }

    [Fact]
    public void A_new_command_ends_what_its_author_could_redo_and_nobody_elses()
    {
        using var project = CommandProject.Sample();
        project.Commands("claude").Does("scene set crypt lever transform.position [1, 0, 0]");
        project.Commands("claude").Does("undo");
        project.Commands("daniel").Does(MoveTo1);
        project.Commands("daniel").Does("undo");
        project.Commands("daniel").Does(MoveTo3);

        Assert.Equal("There's no undone command by daniel to do again.", project.Commands("daniel").Refuses("redo"));
        project.Commands("claude").Does("redo");
        Assert.Equal("[1, 0, 0]", PositionOf(project, "lever"));
    }

    [Fact]
    public void A_command_that_changed_nothing_leaves_what_could_be_redone()
    {
        using var project = CommandProject.Sample();
        project.Commands().Does(MoveTo1);
        project.Commands().Does("undo");

        project.Commands().Does("scene set crypt door transform.position [0, 0, 4.5]");
        project.Commands().Refuses("scene set crypt attic model 1");

        project.Commands().Does("redo");
        Assert.Equal("[1, 0, 0]", PositionOf(project));
    }

    [Fact]
    public void A_removed_value_comes_back_between_the_same_keys()
    {
        using var project = CommandProject.Sample();
        var before = project.Files();
        var commands = project.Commands();
        commands.Does("scene unset crypt door transform");
        commands.Does("scene unset crypt door opens-with");

        commands.Does("undo");
        commands.Does("undo");

        Assert.Equal(before, project.Files());
    }

    [Fact]
    public void Undo_says_so_when_the_file_is_gone()
    {
        using var project = CommandProject.Sample();
        project.Commands().Does(MoveTo1);
        File.Delete(project.FileOf("crypt"));

        Assert.Equal("There's no content/scenes/crypt.json in the project.", project.Commands().Refuses("undo"));
        Assert.False(File.Exists(project.FileOf("crypt")));
    }
}
