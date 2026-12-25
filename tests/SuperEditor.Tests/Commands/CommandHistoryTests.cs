namespace SuperEditor.Tests.Commands;

public class CommandHistoryTests() : ProjectTests(CommandProject.Sample())
{
    private const string MoveTo1 = "scene set crypt door transform.position [1, 0, 0]";
    private const string MoveTo2 = "scene set crypt door transform.position [2, 0, 0]";
    private const string MoveTo3 = "scene set crypt door transform.position [3, 0, 0]";
    private const string Lock = "scene set crypt door opens-with \"key\"";
    private const string Position = "entities.door.transform.position in content/scenes/crypt.json";

    private string PositionOf(string entity = "door") =>
        Project.Open().Scene!.Find(entity)!.Components["transform"].GetProperty("position").GetRawText();

    private void ByHand(string from, string to)
    {
        string text = Project.Read("crypt");
        Assert.Contains(from, text);
        Project.Write("crypt", text.Replace(from, to));
    }

    [Fact]
    public void An_editor_started_later_undoes_and_redoes_what_an_earlier_one_did()
    {
        Project.Commands().Does(MoveTo1);
        Project.Commands().Does(MoveTo2);

        Assert.Equal($"Took back {MoveTo2}.", Project.Commands().Does("undo").Text);
        Assert.Equal("[1, 0, 0]", PositionOf());
        Assert.Equal($"Took back {MoveTo1}.", Project.Commands().Does("undo").Text);
        Assert.Equal("[0, 0, 4.5]", PositionOf());
        Assert.Equal("There's no command by daniel to undo.", Project.Commands().Refuses("undo"));

        Assert.Equal($"Did again {MoveTo1}.", Project.Commands().Does("redo").Text);
        Assert.Equal($"Did again {MoveTo2}.", Project.Commands().Does("redo").Text);
        Assert.Equal("[2, 0, 0]", PositionOf());
        Assert.Equal("There's no undone command by daniel to do again.", Project.Commands().Refuses("redo"));
    }

    [Fact]
    public void Two_editors_open_at_once_share_one_history()
    {
        var one = Project.Commands();
        var other = Project.Commands();

        one.Does(MoveTo1);
        other.Does("undo");
        one.Does("redo");

        Assert.Equal("[1, 0, 0]", PositionOf());
        Assert.Equal(3, Project.Journal().Length);
    }

    [Fact]
    public void Undo_takes_back_the_callers_own_last_command_and_not_the_last_one_anyone_ran()
    {
        Project.Commands("daniel").Does(MoveTo1);
        Project.Commands("claude").Does(Lock);

        Assert.Equal($"Took back {MoveTo1}.", Project.Commands("daniel").Does("undo").Text);

        Assert.Equal("[0, 0, 4.5]", PositionOf());
        Assert.Equal("\"key\"", Project.Open().Scene!.Find("door")!.Components["opens-with"].GetRawText());
        Assert.Equal("There's no command by daniel to undo.", Project.Commands("daniel").Refuses("undo"));
        Assert.Equal($"Took back {Lock}.", Project.Commands("claude").Does("undo").Text);
    }

    [Fact]
    public void Undo_refuses_a_value_that_was_changed_by_hand_and_leaves_the_file_alone()
    {
        Project.Commands().Does(MoveTo1);
        ByHand("[1, 0, 0]", "[1, 5, 0]");
        var before = Project.Files(withState: true);

        Assert.Equal($"Can't undo {MoveTo1}: {Position} was changed since, outside the editor.", Project.Commands().Refuses("undo"));

        Assert.Equal(before, Project.Files(withState: true));
    }

    [Theory]
    [InlineData("\"opens-with\": \"lever\"", "\"opens-with\": \"spell\"")]
    [InlineData("[1, 0, 0]", "[1.0,0,0]")]
    public void Undo_goes_ahead_when_something_else_was_changed_by_hand_or_the_value_is_only_written_another_way(string from, string to)
    {
        string before = Project.Read("crypt");
        Project.Commands().Does(MoveTo1);
        ByHand(from, to);

        Project.Commands().Does("undo");

        Assert.Equal("[0, 0, 4.5]", PositionOf());
        Assert.Equal(before.Replace(from, to), Project.Read("crypt"));
    }

    [Fact]
    public void Undo_refuses_a_value_another_author_has_changed_since_and_says_who()
    {
        Project.Commands("daniel").Does(MoveTo1);
        Project.Commands("claude").Does(MoveTo2);
        var before = Project.Files(withState: true);

        Assert.Equal($"Can't undo {MoveTo1}: {Position} was changed since, by claude with {MoveTo2}.", Project.Commands("daniel").Refuses("undo"));
        Assert.Equal(before, Project.Files(withState: true));

        // With claude's change taken back, the value is daniel's again.
        Project.Commands("claude").Does("undo");
        Project.Commands("daniel").Does("undo");
        Assert.Equal("[0, 0, 4.5]", PositionOf());
    }

    [Theory]
    [InlineData("scene set crypt door transform {\"position\": [1, 0, 0]}", "scene set crypt door transform.scale 2", "entities.door.transform")]
    [InlineData("scene set crypt spawn model \"grass.glb\"", "scene rename crypt spawn field", "entities.spawn.model")]
    public void Undo_says_who_changed_a_value_inside_the_one_it_would_put_back_or_renamed_its_entity(string command, string later, string value)
    {
        Project.Commands("daniel").Does(command);
        Project.Commands("claude").Does(later);

        Assert.Equal(
            $"Can't undo {command}: {value} in content/scenes/crypt.json was changed since, by claude with {later}.",
            Project.Commands("daniel").Refuses("undo"));
    }

    [Fact]
    public void Undo_blames_nobody_for_a_change_made_by_hand_after_another_author()
    {
        Project.Commands("daniel").Does(MoveTo1);
        Project.Commands("claude").Does(MoveTo2);
        ByHand("[2, 0, 0]", "[2, 9, 0]");

        Assert.EndsWith("was changed since, outside the editor.", Project.Commands("daniel").Refuses("undo"));
    }

    [Fact]
    public void Undo_makes_no_second_entity_when_the_one_it_removed_a_value_from_was_renamed()
    {
        Project.Commands().Does("scene unset crypt door opens-with");
        ByHand("\"door\": {", "\"gate\": {");
        var before = Project.Files();

        Assert.EndsWith("was changed since, outside the editor.", Project.Commands().Refuses("undo"));
        Assert.Equal(before, Project.Files());
    }

    [Fact]
    public void Redo_refuses_a_value_that_is_no_longer_what_it_was_before()
    {
        Project.Commands("daniel").Does(MoveTo1);
        Project.Commands("daniel").Does("undo");
        Project.Commands("claude").Does(MoveTo2);

        Assert.Equal($"Can't redo {MoveTo1}: {Position} was changed since, by claude with {MoveTo2}.", Project.Commands("daniel").Refuses("redo"));
        Assert.Equal("[2, 0, 0]", PositionOf());

        ByHand("[2, 0, 0]", "[7, 0, 0]");
        Assert.EndsWith("was changed since, outside the editor.", Project.Commands("daniel").Refuses("redo"));
        Assert.Equal("[7, 0, 0]", PositionOf());
    }

    [Fact]
    public void Redo_says_who_undid_the_value_it_starts_from()
    {
        Project.Commands("claude").Does(MoveTo2);
        Project.Commands("daniel").Does(MoveTo1);
        Project.Commands("daniel").Does("undo");
        Project.Commands("claude").Does("undo");

        Assert.Equal($"Can't redo {MoveTo1}: {Position} was changed since, by claude with undo.", Project.Commands("daniel").Refuses("redo"));
    }

    [Fact]
    public void A_new_command_ends_what_its_author_could_redo_and_nobody_elses()
    {
        Project.Commands("claude").Does("scene set crypt lever transform.position [1, 0, 0]");
        Project.Commands("claude").Does("undo");
        Project.Commands("daniel").Does(MoveTo1);
        Project.Commands("daniel").Does("undo");
        Project.Commands("daniel").Does(MoveTo3);

        Assert.Equal("There's no undone command by daniel to do again.", Project.Commands("daniel").Refuses("redo"));
        Project.Commands("claude").Does("redo");
        Assert.Equal("[1, 0, 0]", PositionOf("lever"));
    }

    [Fact]
    public void A_command_that_changed_nothing_leaves_what_could_be_redone()
    {
        Project.Commands().Does(MoveTo1);
        Project.Commands().Does("undo");

        Project.Commands().Does("scene set crypt door transform.position [0, 0, 4.5]");
        Project.Commands().Refuses("scene set crypt attic model 1");

        Project.Commands().Does("redo");
        Assert.Equal("[1, 0, 0]", PositionOf());
    }

    [Fact]
    public void A_removed_value_comes_back_between_the_same_keys()
    {
        var before = Project.Files();
        var commands = Project.Commands();
        commands.Does("scene unset crypt door transform");
        commands.Does("scene unset crypt door opens-with");

        commands.Does("undo");
        commands.Does("undo");

        Assert.Equal(before, Project.Files());
    }

    [Fact]
    public void Undo_says_so_when_the_file_is_gone()
    {
        Project.Commands().Does(MoveTo1);
        File.Delete(Project.FileOf("crypt"));

        Assert.Equal("There's no content/scenes/crypt.json in the project.", Project.Commands().Refuses("undo"));
        Assert.False(File.Exists(Project.FileOf("crypt")));
    }
}
