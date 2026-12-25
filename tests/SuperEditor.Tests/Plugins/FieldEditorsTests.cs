using System.Text.Json;
using Super.Ui;
using SuperEditor.Fields;
using SuperEditor.Forms;
using SuperEditor.Records;
using SuperEditor.Tests.Commands;

namespace SuperEditor.Tests.Plugins;

/// <summary>Which editor a field gets when a project has some of its own.</summary>
public class FieldEditorsTests
{
    private static readonly FieldSchema Schema = FieldSchema.Read(Text);

    private const string Text = """
        {
          "type": "object",
          "properties": {
            "tint": { "type": "string", "x-super": { "kind": "tint" } },
            "name": { "type": "string" },
            "path": { "type": "array", "items": { "type": "number" }, "x-super": { "kind": "spline" } },
            "tints": { "type": "array", "items": { "$ref": "#/properties/tint" } },
            "paths": { "type": "array", "items": { "$ref": "#/properties/path" } }
          }
        }
        """;

    private static FieldSchema Field(string name) => Schema.Field(name)!;

    [Fact]
    public void A_projects_editor_has_the_fields_of_the_kind_it_names_and_the_editors_own_have_the_rest()
    {
        var tints = new Of("tint");
        var editors = new FieldEditors(new Plugin(tints));

        // The editor has something for this as well, as it's a text, and for one of a kind it doesn't know it has none.
        Assert.Same(tints, editors.For(Field("tint")));
        Assert.NotNull(FieldEditors.Own.For(Field("tint")));
        Assert.NotNull(editors.For(Field("name")));
        Assert.NotSame(tints, editors.For(Field("name")));
        Assert.Null(editors.For(Field("path")));
    }

    [Fact]
    public void A_list_of_what_only_the_project_has_an_editor_for_can_be_edited()
    {
        var editors = new FieldEditors(new Plugin(new Of("spline")));

        Assert.Null(FieldEditors.Own.For(Field("paths")));
        Assert.NotNull(editors.For(Field("paths")));
        Assert.NotNull(editors.For(Field("tints")));
    }

    [Fact]
    public void The_first_of_a_projects_editors_that_wants_a_field_has_it()
    {
        var first = new Of("tint");
        var editors = new FieldEditors(new Plugin(first, new Of("tint")), new Plugin(new Of("tint")));

        Assert.Same(first, editors.For(Field("tint")));
    }

    [Fact]
    public void What_an_editor_sends_that_is_not_JSON_is_refused_and_changes_nothing()
    {
        using var project = CommandProject.Sample();
        var records = new RecordSession(project.Open());
        records.Reveal("items/axe");
        var edits = new FieldEdits(records, project.Commands());
        var field = new FormField("chopPower", "Chop power", records.CatalogSchema!.Field("chopPower")!, records.Value(records.Shown!, "chopPower"), Required: false);
        var before = project.Files();

        edits.Set(field, "five");

        Assert.Contains("isn't one JSON value", edits.Refused("chopPower"));
        Assert.Equal(before, project.Files());
    }

    private sealed class Plugin(params IFieldEditor[] editors) : IFieldPlugin
    {
        public IReadOnlyList<IFieldEditor> Editors => editors;
    }

    /// <summary>An editor for the fields of one kind, which shows none of them.</summary>
    private sealed class Of(string kind) : IFieldEditor
    {
        public bool Edits(IFieldSchema schema) => schema.Hint("kind") is { ValueKind: JsonValueKind.String } hint && hint.ValueEquals(kind);

        public UiView Beside(IField field) => new Spacer();
    }
}
