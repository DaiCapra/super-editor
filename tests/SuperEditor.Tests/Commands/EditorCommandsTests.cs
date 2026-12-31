using SuperEditor.Commands;
using SuperEditor.Logging;
using SuperEditor.Tests.Logging;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Commands;

public class EditorCommandsTests() : ProjectTests(CommandProject.Sample())
{
    private const string Set = "scene set crypt door/handle transform.position [1, 0, 2]";

    [Fact]
    public void Says_which_commands_there_are_when_one_is_not_known()
    {
        var commands = Project.Commands();

        Assert.Equal("There's no command paint. The commands are scene set, scene unset, scene change, scene arrange, scene aim, scene apply, scene revert, scene replace, scene unpack, scene extract, scene new, prefab new, prefab variant, prefab convert, scene add, scene place, scene copy, scene move, scene rename, scene remove, scene take-out, scene capture, scene bring, scene describe, set, unset, add, copy, rename, move, remove, select, camera frame, camera view, camera place, check, schemas refresh, defender exclude, defender include, undo, redo.", commands.Refuses("paint door red"));
        Assert.Equal("There's no command scene sett. The ones that start with scene are scene set, scene unset, scene change, scene arrange, scene aim, scene apply, scene revert, scene replace, scene unpack, scene extract, scene new, scene add, scene place, scene copy, scene move, scene rename, scene remove, scene take-out, scene capture, scene bring, scene describe.", commands.Refuses("scene sett crypt"));
        Assert.Equal("There's no command scene. The ones that start with scene are scene set, scene unset, scene change, scene arrange, scene aim, scene apply, scene revert, scene replace, scene unpack, scene extract, scene new, scene add, scene place, scene copy, scene move, scene rename, scene remove, scene take-out, scene capture, scene bring, scene describe.", commands.Refuses("scene"));
        Assert.StartsWith("There's no command here.", commands.Refuses("  "));
    }

    [Fact]
    public void Says_how_a_command_is_written_when_its_arguments_are_wrong()
    {
        var commands = Project.Commands();

        Assert.Equal(
            "scene set needs more after it. It's written scene set <scene> <entity> <component.value> <json>, such as scene set crypt door/handle transform.position [1, 0, 2].",
            commands.Refuses("scene set crypt door/handle"));
        Assert.StartsWith("scene set needs more after it.", commands.Refuses("scene set crypt door/handle transform.position"));
        Assert.StartsWith("scene unset doesn't take 4 at its end.", commands.Refuses("scene unset crypt door/handle transform.scale 4"));
        Assert.Equal("undo takes nothing after it, and this has 3.", commands.Refuses("undo 3"));
    }

    [Fact]
    public void Says_so_when_no_project_is_open()
    {
        var commands = new EditorCommands(SceneSession.Start(null));

        Assert.Equal("No project is open. Start the editor with a project's folder to run commands on it.", commands.Refuses("undo"));
    }

    [Fact]
    public void Keeps_the_last_answer_and_counts_every_command_whether_it_did_anything_or_not()
    {
        var commands = Project.Commands();
        Assert.Null(commands.Last);

        var done = commands.Run(Set);
        Assert.Equal(done, commands.Last);
        Assert.Equal(1, commands.Revision);

        var refused = commands.Run("paint");
        Assert.Equal(refused, commands.Last);
        Assert.Equal(2, commands.Revision);
    }

    [Fact]
    public void The_open_scene_has_the_new_value_as_soon_as_the_command_is_done()
    {
        var session = Project.Open();
        session.Select("door/handle");

        new EditorCommands(session).Does(Set);

        Assert.Equal(new(1f, 0f, 2f), SceneTransform.Values(session.Scene!.Find("door/handle")!)!.Value.Position);
        Assert.Equal("door/handle", session.Selected);
    }

    [Fact]
    public void Notes_each_command_and_its_answer_in_the_log()
    {
        var log = new EditorLog();
        var commands = new EditorCommands(Project.Open(), log);

        commands.Run(Set);
        commands.Run("scene set crypt attic transform {}");

        Assert.Equal(
            [
                new LogLine(LogKind.Command, Set),
                new LogLine(LogKind.Command, "crypt: door/handle transform.position is [1, 0, 2]."),
                new LogLine(LogKind.Command, "scene set crypt attic transform {}"),
                new LogLine(LogKind.Command, commands.Last!.Text, Problem: true),
            ],
            log.Lines.Untimed());
    }

    [Fact]
    public void An_answer_of_several_lines_gets_as_many_in_the_log_and_the_first_is_what_was_said()
    {
        using var project = TempProject.With(("yard", """{ "entities": { "gate": { "open": true }, "zone": {} } }"""));
        var log = new EditorLog();

        new EditorCommands(project.Open(), log).Run("scene describe yard");

        Assert.Equal(["scene describe yard", "yard", "  gate: open true", "  zone"], log.Lines.Select(line => line.Text));
        Assert.Equal("yard", log.Said?.Text);
    }

    [Fact]
    public void Runs_for_whoever_is_signed_in_when_nobody_is_named()
    {
        new EditorCommands(Project.Open()).Does(Set);

        Assert.Equal(Environment.UserName, Assert.Single(Project.Entries()).Author);
    }

    [Fact]
    public void Takes_a_command_written_over_several_lines_as_one()
    {
        var result = Project.Commands().Does("scene set crypt door/handle transform.position [1,\r\n0,\n2]\n");

        Assert.Equal("crypt: door/handle transform.position is [1,  0, 2].", result.Text);
    }

    [Fact]
    public void Makes_a_folder_for_its_state_that_git_leaves_out()
    {
        Project.Commands().Does(Set);

        Assert.Equal("*\n", File.ReadAllText(Project.State(".gitignore")));
        Assert.True(File.Exists(Project.State("journal.jsonl")));
    }

    [Fact]
    public void Keeps_its_state_beside_the_scenes_when_they_are_in_no_project()
    {
        using var project = new TempProject();
        string file = project.WriteFile("yard.scene", """{ "entities": { "gate": {} } }""");

        new EditorCommands(SceneSession.Start(file)).Does("scene set yard gate open true");

        Assert.Equal("""{ "entities": { "gate": { "open": true } } }""", File.ReadAllText(file));
        Assert.Contains("\"file\":\"yard.scene\"", Assert.Single(project.Journal()));
    }

    [Fact]
    public void Refuses_while_another_command_holds_the_lock_and_leaves_the_files_alone()
    {
        var before = Project.Files();

        using (new StateFolder(new ProjectFolder(Project.Root)).Lock())
        {
            Assert.Equal("Another command is running on this project. Try again when it's done.", Project.Commands().Refuses(Set));
        }

        Assert.Equal(before, Project.Files());
        Project.Commands().Does(Set);
    }

    [Fact]
    public async Task Waits_a_moment_for_another_command_to_end()
    {
        var held = new StateFolder(new ProjectFolder(Project.Root)).Lock();
        var ending = Task.Run(async () =>
        {
            await Task.Delay(200);
            held.Dispose();
        });

        Project.Commands().Does(Set);
        await ending;
    }

    [Fact]
    public async Task Loses_nothing_when_several_run_commands_at_once()
    {
        await Task.WhenAll(Enumerable.Range(1, 4).Select(pillar => Task.Run(() =>
            Project.Commands($"agent-{pillar}").Does($"scene set crypt pillars/pillar-{pillar} pointLight {{\"range\": {pillar}}}"))));

        var session = Project.Open();
        Assert.All(Enumerable.Range(1, 4), pillar => Assert.True(session.Scene!.Find($"pillars/pillar-{pillar}")!.Has("pointLight")));
        Assert.Equal([1, 2, 3, 4], Project.Entries().Select(entry => entry.Number));
    }

    [Fact]
    public void Writes_nothing_of_a_command_that_stops_half_way()
    {
        var commands = With(CommandEffect.Edit, call =>
        {
            call.Values.Set("content/scenes/crypt.scene", ["entities", "door", "opensWith"], "\"key\"");
            throw new CommandRefused("That's as far as it goes.");
        });

        Project.ChangesNothing(_ => Assert.Equal("That's as far as it goes.", commands.Refuses("test")));
    }

    [Fact]
    public void Undoes_every_change_of_a_command_that_made_several_in_more_than_one_file()
    {
        var before = Project.Files();
        var commands = With(CommandEffect.Edit, call =>
        {
            call.Values.Set("content/scenes/crypt.scene", ["entities", "door", "opensWith"], "\"key\"");
            call.Values.Set("content/scenes/crypt.scene", ["entities", "door", "opensWith"], "\"spell\"");
            call.Values.Remove("content/prefabs/props/torch.prefab", ["entities", "torch", "children", "flame"]);
            return new CommandResult(true, "Done.");
        });

        commands.Does("test");
        Assert.Equal(3, Project.Entries()[0].Changes!.Count);
        commands.Does("undo");

        Assert.Equal(before["content/scenes/crypt.scene"], Project.Files()["content/scenes/crypt.scene"]);
        Assert.NotNull(SceneSession.Start(Project.FileOf("props/torch.prefab")).Scene!.Find("torch/flame"));
    }

    [Fact]
    public void Writes_nothing_of_a_command_that_said_it_changes_nothing()
    {
        var before = Project.Files();
        var commands = With(CommandEffect.None, call =>
        {
            call.Values.Remove("content/scenes/crypt.scene", ["entities", "door"]);
            return new CommandResult(true, "Looked at the door.");
        });

        Assert.Equal("test is listed as changing nothing, so what it changed wasn't written.", commands.Refuses("test"));
        Assert.Equal(before, Project.Files());
    }

    /// <summary>The project's commands with one more, called test, that does what a test gives it.</summary>
    private EditorCommands With(CommandEffect effect, Func<CommandCall, CommandResult> run) =>
        new(Project.Open(), author: "daniel", commands: [.. CommandList.All, new("test", "", "Does what a test gives it.", "test", run, effect)]);

    [Fact]
    public void A_command_in_place_of_the_last_one_is_one_step_with_it()
    {
        var files = Project.Files();
        var log = new EditorLog();
        var commands = new EditorCommands(Project.Open(), log);
        commands.Does("scene set crypt door transform.scale [2, 2, 2]");
        var first = Project.Files();
        int lines = log.Lines.Count;

        // The entity has none of these yet, so each makes what it's in and that goes again.
        commands.Does("scene set crypt lever made.up.value 1");
        Assert.True(commands.Instead("scene set crypt lever made.up.value 12").Ok);
        Assert.True(commands.Instead("scene set crypt lever made.up.value 123").Ok);

        Assert.Equal(2, Project.Journal().Length);
        Assert.Equal("scene set crypt lever made.up.value 123", Project.Entries()[^1].Command);
        Assert.Equal(lines + 2, log.Lines.Count);
        commands.Does("undo");
        Assert.Equal(first, Project.Files());
        commands.Does("undo");
        Assert.Equal(files, Project.Files());
    }

    [Fact]
    public void Taking_the_last_command_back_leaves_no_trace_of_it()
    {
        var files = Project.Files();
        var commands = Project.Commands();
        commands.Does(Set);

        Assert.True(commands.Instead(null).Ok);

        Assert.Equal(files, Project.Files());
        Assert.Empty(Project.Journal());
        Assert.True(commands.Instead(null).Ok);
        Assert.Equal(files, Project.Files());
    }

    [Fact]
    public void Runs_as_any_other_when_another_author_came_between()
    {
        var commands = Project.Commands();
        commands.Does(Set);
        Project.Commands("agent").Does("scene set crypt door/handle transform.position [5, 0, 2]");

        Assert.True(commands.Instead("scene set crypt door/handle transform.position [6, 0, 2]").Ok);

        Assert.Equal(3, Project.Journal().Length);
    }

    [Fact]
    public void Keeps_what_was_done_when_the_command_in_its_place_is_refused()
    {
        var commands = Project.Commands();
        commands.Does(Set);
        var files = Project.Files();

        Assert.False(commands.Instead("scene set crypt nobody transform.position [6, 0, 2]").Ok);

        Assert.Equal(files, Project.Files());
        Assert.Single(Project.Journal());
        Assert.True(commands.Instead(null).Ok);
        Assert.Empty(Project.Journal());
    }
}
