using Super;
using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Palette;
using SuperEditor.Tests.Play;
using SuperEditor.Tests.Records;
using SuperEditor.Tests.Speed;
using Xunit.Abstractions;

namespace SuperEditor.Tests.Palette;

/// <summary>Files and records opened from the command palette in the editor itself, on the sample project.</summary>
[Collection(ProgramsStartedForReal.Name)]
public class QuickOpenInEditorTests(ITestOutputHelper output)
{
    /// <summary>What an edit can take to show, by the speed budget of <c>plans/editor.md</c>.</summary>
    private static readonly TimeSpan Budget = TimeSpan.FromMilliseconds(100);

    private static RecordHost With5000Files() => RecordHost.Start(before: project =>
    {
        for (int i = 0; i < 5000; i++)
        {
            project.WriteFile($"content/textures/set-{i % 50}/tile-{i}.png", "");
        }
    });

    /// <summary>Opens the palette, types this and presses Enter.</summary>
    private static void Open(RecordHost host, string typed)
    {
        host.Press(Key.F1);
        host.Type(typed);
        host.Press(Key.Enter);
        host.Run.Ticks(3);
        Assert.False(host.Has(CommandPalette.PanelId));
    }

    [Fact]
    public void Part_of_a_records_name_and_enter_show_its_form()
    {
        using var host = RecordHost.Start();

        Open(host, "stee");

        Assert.True(host.Has("records"));
        Assert.Equal("steel-axe.json", Path.GetFileName(host.Records.Selected));
        Assert.True(host.Has("edit:weight"));
        Assert.Equal(0, host.Game.Commands.Revision);
    }

    [Fact]
    public void A_scenes_name_and_enter_open_it_in_the_scene_view()
    {
        using var host = RecordHost.Start();

        Open(host, "props/tor");

        Assert.Equal("props/torch", host.Session.Name);
        Assert.True(host.Has("scene-view"));
        Assert.True(host.Has("hierarchy"));
    }

    [Fact]
    public void A_models_name_and_enter_show_it_in_the_files()
    {
        using var host = RecordHost.Start();

        Open(host, "lid.glb");

        Assert.True(host.Has("files"));
        Assert.Equal("models/sarcophagus-lid.glb", host.Game.Files.Selected);
        Assert.True(host.Has(ContentGridPanel.ItemId("models/sarcophagus-lid.glb")));
        Assert.False(host.Game.Files.Large);
    }

    /// <summary>The records show before the files and the scene do, so they have to be put away for either.</summary>
    [Fact]
    public void What_is_opened_comes_in_place_of_the_records()
    {
        using var host = RecordHost.Start("items/axe");

        Open(host, "lid.glb");
        Assert.True(host.Has("files"));
        Assert.Equal("models/sarcophagus-lid.glb", host.Game.Files.Selected);

        host.Reveal("items/axe");
        Assert.True(host.Has("records"));
        Open(host, "crypt.scene");
        Assert.True(host.Has("scene-view"));
        Assert.Equal("crypt", host.Session.Name);
    }

    [Fact]
    public void A_click_on_a_files_row_opens_it_and_the_row_says_what_and_where_it_is()
    {
        using var host = RecordHost.Start();
        host.Press(Key.F1);
        Assert.True(host.Shows("Type a command, or the name of a file or record"));
        host.Type("bread");
        host.Run.Ticks(10);

        string record = CommandPalette.FileRowId("items/bread.json");
        var row = host.Run.FrameOf(record);
        string[] inRow = [.. host.Run.ShownText.Where(text => row.Contains(text.Frame.Middle.X, text.Frame.Middle.Y)).Select(text => text.Text)];

        // The scene view's toolbar is behind the row, and what's in front comes last.
        Assert.Equal(["bread", "content/items", "Record"], inRow.TakeLast(3));
        Assert.True(host.Has(CommandPalette.FileRowId("models/bread.glb")));

        host.Click(record);
        host.Run.Ticks(3);
        Assert.False(host.Game.Palette.Open);
        Assert.Equal("bread.json", Path.GetFileName(host.Records.Selected));
        Assert.True(host.Has("edit:weight"));
    }

    [Fact]
    public void Says_that_files_were_looked_for_too_when_nothing_fits()
    {
        using var host = RecordHost.Start();

        host.Press(Key.F1);
        host.Type("xyzzy");

        Assert.True(host.Shows("No command, file or record matches."));
    }

    /// <summary>From opening the palette, which starts the look for the files, to a frame with it.</summary>
    [Fact]
    public void With_5000_files_it_opens_within_100_ms()
    {
        using var host = With5000Files();
        var palette = host.Game.Palette;

        SpeedBudget.Keeps(
            output,
            Budget,
            _ =>
            {
                palette.Show();
                host.Run.Ticks(1);
            },
            _ =>
            {
                Assert.True(host.Has(CommandPalette.PanelId));
                palette.Close();
                host.Run.Ticks(2);
            });
    }

    /// <summary>From a letter that fits all of the files to a frame with the first of them.</summary>
    [Fact]
    public void With_5000_files_a_letter_shows_what_it_finds_within_100_ms()
    {
        using var host = With5000Files();
        var palette = host.Game.Palette;
        palette.Show();
        host.Run.Ticks(10);

        SpeedBudget.Keeps(
            output,
            Budget,
            round =>
            {
                palette.Search(round % 2 == 0 ? "tile" : "til");
                host.Run.Ticks(1);
            },
            _ =>
            {
                Assert.Equal(5000, palette.Matches.OfType<FileMatch>().Count());
                Assert.InRange(host.Run.Elements.Count(element => element.Role == UiRole.Option && element.Label.StartsWith("tile-")), 8, 100);
            });
    }

    /// <summary>The list makes only the rows near the ones in sight, and the highlight can go to any of them.</summary>
    [Fact]
    public void The_highlight_goes_round_to_the_last_of_many_files()
    {
        using var host = RecordHost.Start(before: project =>
        {
            for (int i = 100; i < 400; i++)
            {
                project.WriteFile($"content/textures/tile-{i}.png", "");
            }
        });
        host.Press(Key.F1);
        host.Type("tile");
        host.Run.Ticks(10);
        Assert.False(host.Has(CommandPalette.FileRowId("textures/tile-399.png")));

        host.Press(Key.Up);
        host.Run.Ticks(3);

        var last = host.Run.FrameOf(CommandPalette.FileRowId("textures/tile-399.png"));
        var panel = host.Run.FrameOf(CommandPalette.PanelId);
        Assert.True(last.Y >= host.Run.FrameOf(CommandPalette.FieldId).Bottom && last.Bottom <= panel.Bottom + 0.1f);

        host.Press(Key.Enter);
        host.Run.Ticks(3);
        Assert.Equal("textures/tile-399.png", host.Game.Files.Selected);
    }
}
