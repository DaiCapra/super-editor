using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Tests.Files;

namespace SuperEditor.Tests.Commands;

public class RecordedValuesTests() : ProjectTests(TempProject.With(("yard", Yard)))
{
    private const string Yard = """{ "entities": { "gate": { "open": true } } }""";
    private const string YardFile = "content/scenes/yard.json";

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
