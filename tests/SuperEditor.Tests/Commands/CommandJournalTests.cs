using SuperEditor.Commands;

namespace SuperEditor.Tests.Commands;

public class CommandJournalTests
{
    private const string First = "scene set crypt door/handle transform.position [1, 0, 2]";

    [Fact]
    public void Writes_one_line_for_each_command_with_who_ran_it_and_what_changed()
    {
        using var project = CommandProject.Sample();
        project.Commands("daniel").Does(First);
        project.Commands("claude").Does("scene unset crypt lever transform");
        project.Commands("claude").Does("scene set crypt door locked true");
        project.Commands("daniel").Does("undo");
        project.Commands("daniel").Does("redo");

        Assert.Equal(
            [
                """{"number":1,"author":"daniel","command":"scene set crypt door/handle transform.position [1, 0, 2]","changes":[{"file":"content/scenes/crypt.json","path":["entities","door","children","handle","transform","position"],"before":"[0.55, 1.1, 0.12]","after":"[1, 0, 2]"}]}""",
                """{"number":2,"author":"claude","command":"scene unset crypt lever transform","changes":[{"file":"content/scenes/crypt.json","path":["entities","lever","transform"],"before":"{ \"position\": [2.2, 0, 3.6], \"rotation\": [0, -30, 0], \"scale\": [0.2, 1, 0.2] }","next":"model"}]}""",
                """{"number":3,"author":"claude","command":"scene set crypt door locked true","changes":[{"file":"content/scenes/crypt.json","path":["entities","door","locked"],"after":"true","next":"children"}]}""",
                """{"number":4,"author":"daniel","command":"undo","undoes":1}""",
                """{"number":5,"author":"daniel","command":"redo","redoes":1}""",
            ],
            project.Journal());
    }

    [Fact]
    public void Passes_over_a_line_that_was_cut_short_and_goes_on_after_it()
    {
        using var project = CommandProject.Sample();
        var before = project.Files();
        project.Commands().Does(First);
        File.AppendAllText(project.State("journal.jsonl"), "{\"number\":2,\"author\":\"dan");

        project.Commands().Does("scene set crypt door locked true");

        Assert.Equal(3, project.Journal().Length);
        Assert.Equal([1, 2], project.Entries().Select(entry => entry.Number));
        project.Commands().Does("undo");
        project.Commands().Does("undo");
        Assert.Equal(before, project.Files());
    }

    [Fact]
    public void Starts_a_new_history_when_the_folder_was_deleted()
    {
        using var project = CommandProject.Sample();
        project.Commands().Does(First);
        Directory.Delete(project.State(""), recursive: true);

        Assert.Equal("There's no command by daniel to undo.", project.Commands().Refuses("undo"));
        project.Commands().Does("scene set crypt door locked true");
        Assert.StartsWith("{\"number\":1,", Assert.Single(project.Journal()));
    }

    [Fact]
    public void Drops_the_oldest_entries_when_it_is_full_and_goes_on_counting()
    {
        using var project = new TempProject();
        var journal = new CommandJournal(Path.Combine(project.Root, "journal.jsonl"), capacity: 20);

        for (int number = 1; number <= 21; number++)
        {
            journal.Add(journal.Read(), new JournalEntry(number, "daniel", $"command {number}") { Changes = [] });
        }

        // A tenth is dropped at a time, so not every command after that writes the whole file.
        Assert.Equal(Enumerable.Range(4, 18), journal.Read().Select(entry => entry.Number));
    }
}
