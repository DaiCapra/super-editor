using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Records;

namespace SuperEditor.Forms;

/// <summary>
/// The name of a model or of a record. It can be typed, as the thing may not be made yet, or picked from the ones the
/// project has.
/// </summary>
internal sealed class NameEditor : IFieldEditor
{
    public bool Edits(FieldSchema schema) => schema.NamesSomething;

    public UiView Of(FormField field, FieldEdits edits, FormLook look) => new NameControl(field, edits);

    public UiView? Under(FormField field, FieldEdits edits, FormLook look) =>
        edits.Referred(field) is { } record ? new ReferredForm(edits, field, record, look) : null;

    public bool StartsFolded => true;

    private sealed record NameControl(FormField Field, FieldEdits Edits) : UiView
    {
        protected override UiView Build()
        {
            var open = UseState(false);
            return new HStack(VerticalAlignment.Center, 2f)
            {
                new TextEditor().Of(Field, Edits, FormLook.Wide).Frame(maxWidth: UiExtensions.Infinity),
                EditorLook.IconButton(IconName.ChevronDown, 12f, 20f, FieldLook.Height, $"Pick {Field.Label}", Environment.Theme.Colors, () => open.Value = true).Id("pick:" + Field.Path),
            }
            .Popover(open.Value, () => open.Value = false, new NamePicker(Edits, Field.Schema, open, json => Edits.Set(Field, json)));
        }
    }
}

/// <summary>What the popup to pick a name from holds: a box to search in over the names that fit.</summary>
/// <param name="Open">Whether the popup shows, which a pick ends.</param>
/// <param name="OnPick">Takes the JSON of what was picked, which is null for none.</param>
internal sealed record NamePicker(FieldEdits Edits, FieldSchema Schema, State<bool> Open, Action<string> OnPick) : UiView
{
    private const float Width = 250f;
    private const float RowHeight = 24f;
    private const int MostRows = 10;

    protected override UiView Build()
    {
        // The names are looked for once, as the popup opens.
        var names = UseState(Edits.Subject.Names(Schema)).Value;
        var query = UseState("");
        string[] words = query.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        string[] found = [.. names.Where(name => words.All(word => name.Contains(word, StringComparison.OrdinalIgnoreCase)))];
        if (Schema.AllowsNull && words.Length == 0)
        {
            // An empty name is none.
            found = ["", .. found];
        }

        return new VStack(HorizontalAlignment.Leading, 8f)
        {
            FieldLook.Small(
                new TextField("Search", query.Value, typed => query.Value = typed)
                {
                    OnSubmit = _ =>
                    {
                        // Enter picks the first that fits what was typed. With nothing typed, none was meant.
                        if (words.Length > 0 && found.Length > 0)
                        {
                            Pick(found[0]);
                        }
                    },
                }.Id("name-search").DefaultFocus(),
                Environment.Theme),
            found.Length == 0
                ? EditorLook.Note(names.Count == 0 ? Nothing() : "Nothing matches.").Id("name-empty")
                : new ScrollView { new LazyVStack<string>(found, Row, RowHeight) }
                    .Frame(maxWidth: UiExtensions.Infinity, maxHeight: Math.Min(found.Length, MostRows) * RowHeight, alignment: Alignment.TopLeading)
                    .Id("names:" + query.Value),
        }
        .Frame(width: Width, alignment: Alignment.TopLeading);
    }

    private string Nothing() => Schema.IsModel
        ? "The project has no models in its content folder."
        : $"There are no records in {(Schema.To.Count == 0 ? "a catalog this can name" : Wording.Listed(Schema.To))}.";

    private UiView Row(string name)
    {
        var colors = Environment.Theme.Colors;
        string label = name.Length == 0 ? FieldLook.None : name;
        return new Pressable(
            look => new Text(label)
                .FontSize(12f)
                .Foreground(name.Length == 0 ? colors.MutedForeground : colors.Foreground)
                .LineLimit(1)
                .Padding(FieldLook.Inset, 0f)
                .AsRow(RowHeight, selected: false, look.Hovered, colors)
                .CornerRadius(Environment.Theme.RadiusSmall),
            () => Pick(name))
            .Semantics(UiRole.Option, label)
            .Id("name:" + name);
    }

    private void Pick(string name)
    {
        Open.Value = false;
        OnPick(name.Length == 0 ? "null" : JsonValues.Text(name));
    }
}
