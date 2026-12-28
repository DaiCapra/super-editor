using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Tests.Files;

namespace SuperEditor.Tests.Commands;

public class RecordedValuesTests() : ProjectTests(TempProject.With(("yard", Yard)))
{
    private const string Yard = """{ "entities": { "gate": { "open": true } } }""";
    private const string YardFile = "content/scenes/yard.scene";

    [Fact]
    public void Writes_no_file_before_it_is_told_to()
    {
        var values = new RecordedValues(new ProjectFolder(Project.Root));

        Assert.True(values.Set(YardFile, ["entities", "gate", "open"], "false"));

        Assert.Equal("false", values.Get(YardFile, ["entities", "gate", "open"]));
        Assert.Equal(Yard, Project.Read("yard"));

        values.Write(() => { });
        Assert.Equal(Yard.Replace("true", "false"), Project.Read("yard"));
    }

    [Fact]
    public void Puts_the_files_back_when_the_change_could_not_be_noted_in_the_history()
    {
        var values = new RecordedValues(new ProjectFolder(Project.Root));
        values.Set(YardFile, ["entities", "gate", "open"], "false");

        Assert.Throws<IOException>(() => values.Write(() => throw new IOException("The disk is full.")));

        Assert.Equal(Yard, Project.Read("yard"));
    }

    [Fact]
    public void Notes_the_first_object_that_was_missing_as_the_change()
    {
        var values = new RecordedValues(new ProjectFolder(Project.Root));

        values.Set(YardFile, ["entities", "gate", "light", "color", "red"], "1");

        var change = Assert.Single(values.Changes);
        Assert.Equal(["entities", "gate", "light"], change.Path);
        Assert.Null(change.Before);
        Assert.Equal("""{ "color": { "red": 1 } }""", change.After);
    }

    [Fact]
    public void Sets_several_values_at_once_and_keeps_everything_between_them()
    {
        const string text = """{ "a": 1, /* one */ "b": { "c": [1, 2], "d": "x" }, "e": 5 }""";
        Project.Write("yard", text);
        var values = new RecordedValues(new ProjectFolder(Project.Root));

        values.SetEach(YardFile, [(["e"], "6"), (["b", "d"], "\"longer\""), (["a"], "2")]);

        string changed = text.Replace("1, /*", "2, /*").Replace("\"x\"", "\"longer\"").Replace("5", "6");
        Assert.Equal(changed, values.Text(YardFile));
        new CommandHistory([new JournalEntry(1, "daniel", "changes") { Changes = [.. values.Changes] }], "daniel", values).Undo();
        Assert.Equal(text, values.Text(YardFile));
    }

    [Fact]
    public void Refuses_to_set_one_of_several_values_that_is_there_twice()
    {
        Project.Write("yard", """{ "a": { "b": 1, "b": 2 } }""");
        var values = new RecordedValues(new ProjectFolder(Project.Root));

        var refused = Assert.Throws<CommandRefused>(() => values.SetEach(YardFile, [(["a", "b"], "3")]));

        Assert.Equal("a.b in content/scenes/yard.scene is there twice, so it isn't clear which is meant. Take one of them out by hand first.", refused.Message);
    }

    [Fact]
    public void Knows_a_moved_file_by_its_new_name_only()
    {
        var values = new RecordedValues(new ProjectFolder(Project.Root));
        const string barn = "content/scenes/barn.scene";

        values.Move(YardFile, barn);

        Assert.False(values.Exists(YardFile));
        Assert.Null(values.Text(YardFile));
        Assert.Equal(Yard, values.Text(barn));
        values.Set(barn, ["entities", "gate", "open"], "false");
        values.Move(barn, "content/scenes/shed.scene");
        Assert.Equal(Yard, Project.Read("yard"));

        values.Write(() => { });
        Assert.Equal(["content/scenes/shed.scene"], Project.Files().Keys);
        Assert.Equal(Yard.Replace("true", "false"), Project.Read("shed"));
    }

    [Fact]
    public void Puts_a_moved_file_back_when_that_could_not_be_noted_in_the_history()
    {
        var before = Project.Files();
        var values = new RecordedValues(new ProjectFolder(Project.Root));
        values.Set(YardFile, ["entities", "gate", "open"], "false");
        values.Move(YardFile, "content/scenes/new/yard.scene");

        Assert.Throws<IOException>(() => values.Write(() => throw new IOException("The disk is full.")));

        Assert.Equal(before, Project.Files());
        Assert.False(Directory.Exists(Path.Combine(Project.Scenes, "new")));
    }

    [Fact]
    public void Undo_and_redo_give_any_text_to_the_character_after_any_changes()
    {
        string file = Project.FileOf("yard");
        for (int seed = 0; seed < 600; seed++)
        {
            var any = new AnyText(seed);
            var random = new Random(seed);
            string text = any.Object(3);
            File.WriteAllText(file, text);
            var values = new RecordedValues(new ProjectFolder(Project.Root));
            for (int change = 0; change < 4; change++)
            {
                ChangeOne(values, any, random);
            }

            // It goes through the journal, as a command that's undone by a later editor does.
            var journal = new CommandJournal(Path.Combine(Project.Root, $"{seed}.jsonl"));
            journal.Add([], new JournalEntry(1, "daniel", "changes") { Changes = [.. values.Changes] });
            var entries = journal.Read();
            string changed = Text(values);

            new CommandHistory(entries, "daniel", values).Undo();
            Assert.True(Text(values) == text, $"Seed {seed}:\n{text}\n\nbecame\n\n{changed}\n\nand undone\n\n{Text(values)}");

            new CommandHistory([.. entries, new JournalEntry(2, "daniel", "undo") { Undoes = 1 }], "daniel", values).Redo();
            Assert.True(Text(values) == changed, $"Seed {seed}:\n{text}\n\nbecame\n\n{changed}\n\nand redone\n\n{Text(values)}");
        }

        static string Text(RecordedValues values) => values.Get(YardFile, [])!;
    }

    [Fact]
    public void Refuses_a_file_outside_the_project()
    {
        var values = new RecordedValues(new ProjectFolder(Project.Scenes));
        Project.WriteFile("secret.json", "{}");

        var refused = Assert.Throws<CommandRefused>(() => values.Get("../../secret.json", ["a"]));

        Assert.Equal("../../secret.json isn't in the project, so it's left alone.", refused.Message);
    }

    /// <summary>Sets, adds, removes, renames or moves something by chance. What can't be done is left.</summary>
    private static void ChangeOne(RecordedValues values, AnyText any, Random random)
    {
        string[] path = any.Path();
        string[] other = any.Path();
        string? there = values.Get(YardFile, path);
        try
        {
            switch (random.Next(5))
            {
                case 0:
                    values.Set(YardFile, path, "[7]", any.Shuffled());
                    break;
                case 1 when there is not null:
                    values.Remove(YardFile, path, above: random.Next(2) == 0);
                    break;
                case 2 when there is not null && values.Get(YardFile, [.. path[..^1], other[^1]]) is null:
                    values.Rename(YardFile, path, other[^1]);
                    break;
                case 3 when there is not null && values.Get(YardFile, other) is null && !other.Take(path.Length).SequenceEqual(path):
                    var notes = values.Notes(YardFile, path);
                    values.Remove(YardFile, path, above: true);
                    values.Set(YardFile, other, there, any.Shuffled(), notes);
                    break;
                default:
                    values.Set(YardFile, other, "{\n  \"new\": 1, // one\n}", any.Shuffled(), new JsonNotes(["// over", "/* it */"], "// beside"));
                    break;
            }
        }
        catch (CommandRefused)
        {
            // Such as a key that would go in a number.
        }
    }
}
