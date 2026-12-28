using SuperEditor.Commands;

namespace SuperEditor.Tests.Commands;

public class CommandJournalTests() : ProjectTests(CommandProject.Sample())
{
    private const string First = "scene set crypt door/handle transform.position [1, 0, 2]";

    [Fact]
    public void Writes_one_line_for_each_command_with_who_ran_it_and_what_changed()
    {
        Project.Commands("daniel").Does(First);
        Project.Commands("claude").Does("scene unset crypt lever transform");
        Project.Commands("claude").Does("scene set crypt door locked true");
        Project.Commands("daniel").Does("undo");
        Project.Commands("daniel").Does("redo");

        Assert.Equal(
            [
                """{"number":1,"author":"daniel","command":"scene set crypt door/handle transform.position [1, 0, 2]","changes":[{"file":"content/scenes/crypt.scene","path":["entities","door","children","handle","transform","position"],"before":"[0.55, 1.1, 0.12]","after":"[1, 0, 2]"}]}""",
                """{"number":2,"author":"claude","command":"scene unset crypt lever transform","changes":[{"file":"content/scenes/crypt.scene","path":["entities","lever","transform"],"before":"{ \"position\": [2.2, 0, 3.6], \"rotation\": [0, -30, 0], \"scale\": [0.2, 1, 0.2] }","next":"model"}]}""",
                """{"number":3,"author":"claude","command":"scene set crypt door locked true","changes":[{"file":"content/scenes/crypt.scene","path":["entities","door","locked"],"after":"true","next":"children"}]}""",
                """{"number":4,"author":"daniel","command":"undo","undoes":1}""",
                """{"number":5,"author":"daniel","command":"redo","redoes":1}""",
            ],
            Project.Journal());
    }

    [Fact]
    public void Notes_a_moved_file_by_its_two_names_and_not_what_is_in_it()
    {
        Project.Commands("daniel").Does("move models/axe.glb models/tools");

        Assert.Equal(
            """{"number":1,"author":"daniel","command":"move models/axe.glb models/tools","changes":[{"file":"content/items/axe.json","path":["model"],"before":"\"models/axe.glb\"","after":"\"models/tools/axe.glb\""},{"file":"content/models/axe.glb","path":[],"movedTo":"content/models/tools/axe.glb"}]}""",
            Assert.Single(Project.Journal()));
    }

    [Fact]
    public void Reads_what_an_editor_wrote_before_files_could_be_moved()
    {
        Project.Commands().Does("scene set crypt door locked true");
        File.WriteAllLines(Project.State("journal.jsonl"),
        [
            """{"number":1,"author":"daniel","command":"scene set crypt door locked true","changes":[{"file":"content/scenes/crypt.scene","path":["entities","door","locked"],"after":"true","next":"children"}]}""",
            """{"number":2,"author":"daniel","command":"copy items/axe hatchet","changes":[{"file":"content/items/hatchet.json","path":[],"after":"{ \"id\": \"hatchet\" }"}]}""",
            """{"number":3,"author":"daniel","command":"nothing","changes":[{"file":"content/items/hatchet.json","path":[]}]}""",
        ]);
        Project.WriteFile("content/items/hatchet.json", """{ "id": "hatchet" }""");

        Assert.Equal([1, 2], Project.Entries().Select(entry => entry.Number));
        Project.Commands("daniel").Does("undo");
        Project.Commands("daniel").Does("undo");

        Assert.DoesNotContain("content/items/hatchet.json", Project.Files().Keys);
        Assert.DoesNotContain("locked", Project.Read("crypt"));
    }

    [Fact]
    public void Passes_over_a_line_that_was_cut_short_and_goes_on_after_it()
    {
        var before = Project.Files();
        Project.Commands().Does(First);
        File.AppendAllText(Project.State("journal.jsonl"), "{\"number\":2,\"author\":\"dan");

        Project.Commands().Does("scene set crypt door locked true");

        Assert.Equal(3, Project.Journal().Length);
        Assert.Equal([1, 2], Project.Entries().Select(entry => entry.Number));
        Project.Commands().Does("undo");
        Project.Commands().Does("undo");
        Assert.Equal(before, Project.Files());
    }

    [Fact]
    public void Starts_a_new_history_when_the_folder_was_deleted()
    {
        Project.Commands().Does(First);
        Directory.Delete(Project.State(""), recursive: true);

        Assert.Equal("There's no command by daniel to undo.", Project.Commands().Refuses("undo"));
        Project.Commands().Does("scene set crypt door locked true");
        Assert.StartsWith("{\"number\":1,", Assert.Single(Project.Journal()));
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
