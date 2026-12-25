using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Fields;
using SuperEditor.Forms;
using SuperEditor.Records;
using SuperEditor.Tests.Records;

namespace SuperEditor.Tests.Plugins;

/// <summary>What becomes of a field that a project's own editor throws at: it gets the editor's own, and the log says so once.</summary>
public class FailingEditorTests
{
    private const string Cell = "content/items/axe.json>";

    private static string Said(string at) =>
        $"The field editor Failing of src/Crypt.Fields/Crypt.Fields.csproj isn't used for the fields it fails at, as its {at} threw: The pips are all gone.";

    [Theory]
    [InlineData("Edits")]
    [InlineData("Beside")]
    [InlineData("Under")]
    public void A_field_whose_editor_throws_is_edited_with_the_editors_own_and_the_log_says_so_once(string at)
    {
        using var host = PluginProject.Start("items/axe", PluginProject.Failing(at, "The pips\nare all gone."));

        // It failed at both of these, in the form and in the table.
        Assert.Equal("3", host.Value("chopPower"));
        Assert.Equal("2.5", host.Value("weight"));
        Assert.Equal("3", host.Value(Cell + "chopPower"));
        Assert.Equal("2.5", host.Value(Cell + "weight"));

        string before = host.Text("axe");
        host.Enter("chopPower", "5");
        host.Enter(Cell + "weight", "4");
        Assert.Equal(before.Replace("\"chopPower\": 3,", "\"chopPower\": 5,").Replace("\"weight\": 2.5,", "\"weight\": 4,"), host.Text("axe"));

        host.Reveal("items/bread");
        Assert.Equal("15", host.Value("healing.amount"));
        Assert.Equal([Said(at)], host.Problems());
    }

    [Fact]
    public void An_editor_that_throws_nowhere_keeps_its_fields_and_nothing_is_said()
    {
        using var host = PluginProject.Start("items/axe", PluginProject.Failing("nothing", ""));

        // It shows nothing for the fields with a unit.
        Assert.False(host.Has("edit:chopPower"));
        Assert.False(host.Has("edit:weight"));
        Assert.True(host.Has("edit:name"));
        Assert.Empty(host.Problems());
    }

    [Fact]
    public void Items_of_a_list_that_an_editor_throws_at_fall_back_too()
    {
        using var host = Traps("Beside", """
            "hits": { "type": "array", "default": [], "items": { "type": "integer", "x-super": { "unit": "hp" } } },
            "waves": { "type": "array", "default": [], "items": { "type": "object", "properties": {
              "after": { "type": "number", "default": 0, "x-super": { "unit": "s" } },
              "darts": { "type": "integer", "default": 1 }
            } } }
            """, """{ "id": "darts", "hits": [2, 4], "waves": [{ "after": 1.5, "darts": 3 }] }""");

        Assert.Equal("4", host.Value("hits[1]"));
        Assert.Equal("1.5", host.Value("waves[0].after"));

        host.Enter("waves[0].after", "2");

        Assert.Contains("\"after\": 2", host.Text("traps/darts"));
        Assert.Equal([Said("Beside")], host.Problems());
    }

    [Fact]
    public void What_the_editor_has_nothing_of_its_own_for_shows_as_the_file_has_it()
    {
        // A curve is a list the editor doesn't edit, so without the project's editor nothing does.
        const string curve = """{ "type": "array", "items": { "type": "number" }, "x-super": { "kind": "curve", "unit": "s" } }""";
        using var host = Traps(
            "Beside",
            $$"""
            "speed": {{curve}},
            "waves": { "type": "array", "default": [], "items": { "type": "object", "properties": { "rise": {{curve}}, "darts": { "type": "integer", "default": 1 } } } }
            """,
            """{ "id": "darts", "speed": [1, 7], "waves": [{ "rise": [2, 9], "darts": 3 }] }""");

        Assert.True(host.Shows("[1,7]"));
        Assert.False(host.Has("edit:speed"));

        // The rows of a table need an editor for every cell, so each wave is a form of its own now.
        Assert.True(host.Shows("[2,9]"));
        Assert.Equal("3", host.Value("waves[0].darts"));
        Assert.Equal([Said("Beside")], host.Problems());
    }

    [Fact]
    public void An_editor_keeps_the_fields_it_does_well()
    {
        var schema = FieldSchema.Read("""{ "type": "object", "properties": { "good": { "type": "integer" }, "bad": { "type": "integer", "minimum": 0 } } }""");
        var said = new List<string>();
        var editors = new FieldEditors([new Plugin(new ThrowsAtLeast())], (editor, problem) => said.Add($"{editor.GetType().Name}: {problem}"));
        var (good, bad) = (schema.Field("good")!, schema.Field("bad")!);
        var its = editors.For(bad)!;
        Assert.Same(its, editors.For(good));

        its.Beside(new Unset(bad));

        Assert.Same(its, editors.For(good));
        Assert.NotSame(its, editors.For(bad));
        Assert.NotNull(editors.For(bad));
        Assert.Equal(1, editors.Failures);
        Assert.Equal(["ThrowsAtLeast: its Beside threw: There's no room for a least."], said);
    }

    [Fact]
    public void A_view_that_throws_when_it_is_described_gives_its_field_to_another_editor()
    {
        // Only a Super that can guard a view catches this, which the released 4.4 can't.
        if (typeof(UiView).Assembly.GetType("Super.Ui.Guarded") is null)
        {
            return;
        }

        var schema = FieldSchema.Read("""{ "type": "object", "properties": { "level": { "type": "integer" } } }""").Field("level")!;
        var said = new List<string>();
        var editors = new FieldEditors([new Plugin(new GivesCracked())], (editor, problem) => said.Add($"{editor.GetType().Name}: {problem}"));
        var its = editors.For(schema)!;

        using var run = HeadlessGame.Create<Shows>(1, services => services.AddSingleton<Func<UiView>>(() => ReferenceEquals(editors.For(schema), its) ? its.Beside(new Unset(schema)) : new Text("Another has it")));
        run.Ticks(3);

        Assert.Equal(["GivesCracked: the view its Beside gave threw: The glass gave way."], said);
        Assert.Equal(1, editors.Failures);
        Assert.NotSame(its, editors.For(schema));
        Assert.Contains(run.ShownText, shown => shown.Text == "Another has it");
    }

    /// <summary>A game that shows one view, asked for anew every time.</summary>
    private sealed class Shows(Func<UiView> view) : IGame
    {
        public UiView? Ui => view();

        public void Update(GameTime time)
        {
        }
    }

    /// <summary>An editor whose control can't be described.</summary>
    private sealed class GivesCracked : IFieldEditor
    {
        public bool Edits(IFieldSchema schema) => schema.IsOnly("integer");

        public UiView Beside(IField field) => new Cracked();
    }

    private sealed record Cracked : UiView
    {
        protected override UiView Build() => throw new InvalidOperationException("The glass gave way.");
    }

    /// <summary>Starts the editor on a record of a new catalog with these fields, and with the editor that throws.</summary>
    private static RecordHost Traps(string at, string fields, string json) => PluginProject.Start(
        "traps/darts",
        PluginProject.Failing(at, "The pips\nare all gone."),
        project =>
        {
            project.WriteFile("content/.schemas/traps.schema.json", RecordHost.Schema(fields));
            project.WriteFile("content/traps/darts.json", json);
        });

    private sealed class Plugin(params IFieldEditor[] editors) : IFieldPlugin
    {
        public IReadOnlyList<IFieldEditor> Editors => editors;
    }

    /// <summary>A field that no file has a value for.</summary>
    private sealed record Unset(IFieldSchema Schema) : IField
    {
        public string Label => "Unset";

        public string Id => "edit:unset";

        public JsonElement? Value => null;

        public bool Mixed => false;

        public bool InCell => false;

        public void Set(string json) => throw new InvalidOperationException("Nothing sets it.");
    }

    /// <summary>An editor for whole numbers that didn't expect one to have a least.</summary>
    private sealed class ThrowsAtLeast : IFieldEditor
    {
        public bool Edits(IFieldSchema schema) => schema.IsOnly("integer");

        public UiView Beside(IField field) => field.Schema.Says("minimum") is null ? new Spacer() : throw new InvalidOperationException("There's no room for a least.");
    }
}
