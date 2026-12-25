using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.Records;

/// <summary>The window and the commands of a running editor, which know the project's records through the same reading of its files.</summary>
public class SharedRecordsTests
{
    [Fact]
    public void A_command_reads_no_file_again_that_the_window_has_read()
    {
        using var host = RecordHost.Start("items/axe");

        // While this has the file open nobody else can read it, and a record that can't be read has no id.
        using var open = new FileStream(host.FileOf("steel-axe"), FileMode.Open, FileAccess.Read, FileShare.None);
        string why = host.Game.Commands.Refuses("set items/hammer weight 1");

        Assert.StartsWith("items has no hammer. It has ", why);
        Assert.Contains("steel-axe", why);
        Assert.DoesNotContain("couldn't be read", why);
    }

    [Fact]
    public void A_file_changed_by_hand_is_read_again_by_the_next_command_and_then_shows()
    {
        using var host = RecordHost.Start("items/axe");
        host.Project.WriteFile(host.FileOf("bread"), host.Text("bread").Replace("\"id\": \"bread\"", "\"id\": \"loaf\""));

        // Nothing has looked at the folder since.
        Assert.StartsWith("items has no bread.", host.Game.Commands.Refuses("set items/bread weight 7"));
        host.Game.Commands.Does("set items/loaf weight 7");
        host.Run.Ticks(1);

        Assert.Contains("loaf", host.Ids("records"));
        Assert.DoesNotContain("bread", host.Ids("records"));
        host.Reveal("items/loaf");
        Assert.Equal("7", host.Value("weight"));
    }

    [Fact]
    public void An_undo_leaves_a_change_made_by_hand_since_alone()
    {
        using var host = RecordHost.Start("items/axe");
        string before = host.Text("axe");
        host.Game.Commands.Does("set items/axe weight 7");
        host.Rewrite("axe", "\"weight\": 7", "\"weight\": 8");
        Assert.Equal("8", host.Value("weight"));

        host.Undo();
        Assert.EndsWith("weight in content/items/axe.json was changed since, outside the editor.", host.Game.Commands.Last!.Text);
        Assert.Equal("8", host.Value("weight"));

        // Put back as the command left it, it can be undone and done again.
        host.Rewrite("axe", "\"weight\": 8", "\"weight\": 7");
        host.Undo();
        Assert.Equal(before, host.Text("axe"));
        Assert.Equal("2.5", host.Value("weight"));
        host.Game.Commands.Does("redo");
        host.Run.Ticks(1);
        Assert.Equal("7", host.Value("weight"));
        Assert.Equal(3, host.Project.Entries().Count);
    }
}
