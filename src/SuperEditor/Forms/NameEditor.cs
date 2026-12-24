using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Records;

namespace SuperEditor.Forms;

/// <summary>
/// The name of a model or of a record. It can be typed, as the thing may not be made yet, or picked from the ones the
/// project has.
/// </summary>
internal sealed class NameEditor : IFieldEditor
{
    /// <summary>The id of the button that opens the list for a field.</summary>
    public static string PickId(string path) => "pick:" + path;

    public bool Edits(FieldSchema schema) => schema.NamesSomething;

    public UiView Of(FormField field, FieldEdits edits, FormLook look) => new NameControl(field, edits);

    public UiView? Under(FormField field, FieldEdits edits, FormLook look) =>
        edits.Referred(field) is { } record ? new ReferredForm(edits, field, record, look) : null;

    public bool EditsMixed => true;

    public bool Folds => true;

    public bool StartsFolded => true;

    private sealed record NameControl(FormField Field, FieldEdits Edits) : UiView
    {
        protected override UiView Build()
        {
            var open = UseState(false);
            var colors = Environment.Theme.Colors;
            var opener = new Pressable(
                look => new Icon(IconName.ChevronDown)
                    .FontSize(12f)
                    .Foreground(look.Hovered ? colors.Foreground : colors.MutedForeground)
                    .Frame(20f, FieldLook.Height),
                () => open.Value = true)
            {
                Focusable = false,
            }
            .Semantics(UiRole.Button, $"Pick {Field.Label}")
            .Id(PickId(Field.Path));

            return new HStack(VerticalAlignment.Center, 2f)
            {
                new TextEditor().Of(Field, Edits, FormLook.Wide).Frame(maxWidth: UiExtensions.Infinity),
                opener,
            }
            .Popover(open.Value, () => open.Value = false, new NamePicker(Edits, Field.Schema, json =>
            {
                open.Value = false;
                Edits.Set(Field, json);
            }));
        }
    }
}

/// <summary>What the popup to pick a name from holds: a box to search in over the names that fit.</summary>
/// <param name="OnPick">Takes the JSON of what was picked, which is null for none.</param>
internal sealed record NamePicker(FieldEdits Edits, FieldSchema Schema, Action<string> OnPick) : UiView
{
    public const string SearchId = "name-search";
    public const string EmptyId = "name-empty";

    private const float Width = 250f;
    private const float RowHeight = 24f;
    private const int MostRows = 10;

    /// <summary>The id of the row for a name.</summary>
    public static string RowId(string name) => "name:" + name;

    protected override UiView Build()
    {
        // The names are looked for once, as the popup opens.
        var names = UseState(Edits.Names(Schema)).Value;
        var query = UseState("");
        string[] words = query.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        string?[] found = [.. names.Where(name => words.All(word => name.Contains(word, StringComparison.OrdinalIgnoreCase)))];
        if (Schema.AllowsNull && words.Length == 0)
        {
            found = [null, .. found];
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
                }.Id(SearchId).DefaultFocus(),
                Environment.Theme),
            found.Length == 0
                ? new Text(names.Count == 0 ? Nothing() : "Nothing matches.").FontSize(12f).Foreground(Tone.Muted).Id(EmptyId)
                : new ScrollView { new LazyVStack<string>([.. found.Select(name => name ?? "")], Row, RowHeight) }
                    .Frame(maxWidth: UiExtensions.Infinity, maxHeight: Math.Min(found.Length, MostRows) * RowHeight, alignment: Alignment.TopLeading)
                    .Id("names:" + query.Value),
        }
        .Frame(width: Width, alignment: Alignment.TopLeading);
    }

    private string Nothing() => Schema.IsModel
        ? "The project has no models in its content folder."
        : $"There are no records in {(Schema.To.Count == 0 ? "a catalog this can name" : Wording.Listed(Schema.To))}.";

    /// <param name="name">The name, or an empty text for none.</param>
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
                .Frame(height: RowHeight, maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading)
                .Background(EditorLook.RowFill(false, look.Hovered, colors))
                .CornerRadius(Environment.Theme.RadiusSmall),
            () => Pick(name.Length == 0 ? null : name))
            .Semantics(UiRole.Option, label)
            .Id(RowId(name));
    }

    private void Pick(string? name) => OnPick(name is null ? "null" : JsonValues.Text(name));
}
