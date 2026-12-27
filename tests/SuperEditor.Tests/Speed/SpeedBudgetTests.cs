using Super;
using Super.Testing;
using SuperEditor.Browser;
using SuperEditor.Hierarchy;
using SuperEditor.Play;
using SuperEditor.Records;
using SuperEditor.Tests.Commands;
using SuperEditor.Tests.Play;
using SuperEditor.Tests.Records;
using Xunit.Abstractions;
using SuperEditor.Docking;

namespace SuperEditor.Tests.Speed;

/// <summary>
/// The speed budget of <c>plans/editor.md</c>: a project opens in under 3 seconds, and an edit shows in under 100 ms.
/// There's no window and no GPU here, so it's the editor's own work that's timed: reading and writing files, running
/// commands, and building and laying out the interface. These run while no other test does, as those would slow them down.
/// </summary>
[Collection(ProgramsStartedForReal.Name)]
public class SpeedBudgetTests(ITestOutputHelper output)
{
    private static readonly TimeSpan ToOpen = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan ToShowAnEdit = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// From the project's folder to a frame with its scene in it. That's what the program does after its window is there:
    /// find the game, read the scenes, make the editor and lay it out. The two frames that a test's editor always starts
    /// with are timed too, so the real first frame is a little sooner.
    /// </summary>
    [Fact]
    public void A_project_opens_within_3_seconds()
    {
        using var project = CommandProject.Sample();
        HeadlessRun<EditorGame>? opened = null;

        SpeedBudget.Keeps(
            output,
            ToOpen,
            _ => opened = Editor.Start(project.Open(), GamePlay.For(project.Root)),
            _ =>
            {
                using var run = opened!;
                Assert.True(run.Has(HierarchyPanel.RowId("sarcophagus/lid")));
                Assert.True(run.FrameOf("scene-view").Width > 0f);
            });
    }

    [Fact]
    public void An_edit_of_a_record_shows_within_100_ms()
    {
        using var host = RecordHost.Start("items/axe");

        ShowsInTime(host, round => $"set items/axe weight {round + 10}", round => Assert.Equal($"{round + 10}", host.Value("weight")));
    }

    [Fact]
    public void An_edit_of_a_scene_shows_within_100_ms()
    {
        using var host = RecordHost.Start();
        host.Session.Select("door");
        host.Run.Ticks(2);

        ShowsInTime(host, round => $"scene set crypt door transform.position [{round + 10}, 0, 4.5]", round =>
        {
            Assert.Equal($"{round + 10}", host.Value("transform.position.x"));
            Assert.Equal(round + 10f, host.Session.Placed.First(placed => placed.Owner == "door/leaf").World.Translation.X);
        });
    }

    /// <summary>The entity has a form for each component that Super has, which is far more than any in a game.</summary>
    [Fact]
    public void An_edit_of_an_entity_with_every_component_shows_within_100_ms()
    {
        using var host = RecordHost.Start(before: project =>
        {
            string[] names = [.. FieldSchema.Read(project.ReadFile("content/.schemas/scenes.schema.json")).Definitions("components").Select(schema => schema.Name)];
            string components = string.Join(", ", names.Select(name => $"\"{name}\": {(name == "pointLight" ? "{ \"range\": 1 }" : "{}")}"));
            project.Write("crypt", $$"""{ "entities": { "all": { {{components}} } } }""");
        });
        host.Session.Select("all");
        host.Run.Ticks(2);

        ShowsInTime(host, round => $"scene set crypt all pointLight.range {round + 10}", round => Assert.Equal($"{round + 10}", host.Value("pointLight.range")));
    }

    /// <summary>The fields are of the kinds a game's records have most, as each kind has another control to lay out.</summary>
    [Fact]
    public void An_edit_in_a_form_with_200_fields_shows_within_100_ms()
    {
        using var host = FormWith200(
            ("""{ "type": "number", "default": 0, "x-super": { "unit": "kg" } }""", "1.5"),
            ("""{ "type": "integer", "default": 1, "minimum": 0, "maximum": 100 }""", "5"),
            ("""{ "type": "string", "description": "What the player reads." }""", "\"Some text\""),
            ("""{ "enum": ["tool", "weapon", "food"] }""", "\"weapon\""),
            ("""{ "type": "boolean", "default": false }""", "true"));

        ShowsInTime(host, round => $"set traps/dart f0 {round + 10}", round => Assert.Equal($"{round + 10}", host.Value("f0")));
    }

    /// <summary>
    /// The same by hand: a number is typed, and what's timed is from Enter to the end of the frame after the key's. Every
    /// field has a slider here, which is the most there is to lay out for one value.
    /// </summary>
    [Fact]
    public void An_edit_made_with_Enter_in_a_form_with_200_sliders_shows_within_100_ms()
    {
        using var host = FormWith200(("""{ "type": "number", "default": 0, "minimum": 0, "maximum": 10 }""", "0"));

        SpeedBudget.Keeps(
            output,
            ToShowAnEdit,
            _ =>
            {
                host.Run.Input.Press(Key.Enter);
                host.Run.Ticks(2);
            },
            round =>
            {
                Assert.Equal($"{round + 1}", host.Value("f0"));
                Assert.Contains($"\"f0\": {round + 1},", host.Text("traps/dart"));
            },
            before: round => host.Type("f0", $"{round + 1}"));
    }

    /// <summary>
    /// The table is sorted by the field that's edited, so each edit sorts it again. The heaviest come first and the axe
    /// stays the heaviest, so its row stays at the top, where it can be seen.
    /// </summary>
    [Fact]
    public void An_edit_in_a_table_of_1000_records_shows_within_100_ms()
    {
        using var host = RecordHost.Start("items/axe", before: FillTo1000);
        host.Click("sort:weight");
        host.Click("sort:weight");
        Assert.Equal(1000, host.Records.InCatalog.Count(listed => listed.Readable));

        ShowsInTime(host, round => EditAxe(round), round =>
        {
            Assert.Equal("axe", host.Ids("catalog")[0]);
            ShowsAxe(host, round);
        });
    }

    /// <summary>
    /// Each round has an editor of its own that was only just started and shows the catalog, so whatever the first edit
    /// has to read or make that the later ones don't is timed in all of them.
    /// </summary>
    [Fact]
    public void The_first_edit_after_a_start_in_a_catalog_of_1000_records_shows_within_100_ms()
    {
        using var project = CommandProject.Sample();
        FillTo1000(project);
        RecordHost? started = null;

        SpeedBudget.Keeps(
            output,
            ToShowAnEdit,
            round => Edit(started!, EditAxe(round)),
            round =>
            {
                ShowsAxe(started!, round);
                started!.Run.Dispose();
            },
            before: _ =>
            {
                started = new RecordHost(project, Editor.Start(project.Open()));
                started.Reveal("items/axe");
                Assert.Equal(1000, started.Records.InCatalog.Count(listed => listed.Readable));
            });
    }

    /// <summary>
    /// Each round has an editor that was only just started and still shows the scene, so nothing has read the catalog
    /// when the command comes, such as one run from the palette, and it has to read all of it.
    /// </summary>
    [Fact]
    public void An_edit_before_the_records_were_ever_shown_in_a_catalog_of_1000_runs_within_100_ms()
    {
        using var project = CommandProject.Sample();
        FillTo1000(project);
        RecordHost? started = null;

        SpeedBudget.Keeps(
            output,
            ToShowAnEdit,
            round => Edit(started!, EditAxe(round)),
            _ => started!.Run.Dispose(),
            before: _ => started = new RecordHost(project, Editor.Start(project.Open())));
    }

    /// <summary>From a click on a folder with 5,000 files to a frame that shows them, and the same for the look that's taken every now and then.</summary>
    [Fact]
    public void A_folder_of_5000_files_shows_within_100_ms()
    {
        using var host = RecordHost.Start(before: project =>
        {
            for (int i = 0; i < 5000; i++)
            {
                project.WriteFile($"content/textures/tile-{i}.png", "");
            }
        });
        var files = host.Game.Files;
        host.Click(DockHeader.TabId(EditorPanel.Files));

        SpeedBudget.Keeps(
            output,
            ToShowAnEdit,
            _ =>
            {
                files.Enter("textures");
                host.Run.Ticks(1);
            },
            _ =>
            {
                Assert.Equal(5000, files.Items.Count);
                Assert.True(host.Has(ContentGridPanel.ItemId("textures/tile-0.png")));
            },
            before: _ =>
            {
                files.Enter("");
                host.Run.Ticks(1);
            });
    }

    /// <summary>Makes the sample's items a thousand. It has five of its own.</summary>
    private static void FillTo1000(TempProject project)
    {
        for (int i = 5; i < 1000; i++)
        {
            project.WriteFile($"content/items/item-{i}.json", $$"""
                {
                  "$schema": "../.schemas/items.schema.json",
                  "id": "item-{{i}}",
                  "name": "Item {{i}}",
                  "kind": "tool",
                  "model": "models/axe.glb",
                  "weight": {{i * 7 % 100}},
                  "tags": ["wood"],
                }
                """);
        }
    }

    private static string EditAxe(int round) => $"set items/axe weight {round + 100}";

    /// <summary>Checks that what <see cref="EditAxe"/> set shows in the axe's row of the table and in its form.</summary>
    private static void ShowsAxe(RecordHost host, int round)
    {
        Assert.Equal($"{round + 100}", host.Value("content/items/axe.json>weight"));
        Assert.Equal($"{round + 100}", host.Value("weight"));
    }

    /// <summary>Starts the editor on a record with 200 fields, called f0 and so on, that are of each of these kinds in turn.</summary>
    private static RecordHost FormWith200(params (string Schema, string Value)[] kinds)
    {
        var fields = Enumerable.Range(0, 200).Select(i => (Name: $"f{i}", Kind: kinds[i % kinds.Length])).ToList();
        var host = RecordHost.StartOn(
            "traps/dart",
            $$"""{ "id": "dart", {{string.Join(", ", fields.Select(field => $"\"{field.Name}\": {field.Kind.Value}"))}} }""",
            schema: RecordHost.Schema(string.Join(", ", fields.Select(field => $"\"{field.Name}\": {field.Kind.Schema}"))));
        Assert.All(fields, field => Assert.True(host.Has("edit:" + field.Name)));
        return host;
    }

    /// <summary>
    /// Times an edit from its command to the end of the next frame, which has to show it. It's sent as a command, as
    /// that's what an edit by hand becomes and what an agent sends.
    /// </summary>
    private void ShowsInTime(RecordHost host, Func<int, string> command, Action<int> shows) => SpeedBudget.Keeps(
        output,
        ToShowAnEdit,
        round => Edit(host, command(round)),
        shows);

    private static void Edit(RecordHost host, string command)
    {
        host.Game.Commands.Does(command);
        host.Run.Ticks(1);
    }
}
