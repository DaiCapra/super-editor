using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Files;
using SuperEditor.Properties;
using SuperEditor.Records;
using SuperEditor.SceneView;

namespace SuperEditor.Forms;

/// <summary>
/// The name of a model or of a record. It can be typed, as the thing may not be made yet, or picked from the ones the
/// project has.
/// </summary>
internal sealed record NameEditor(FormField Field, FieldEdits Edits) : UiView
{
    protected override UiView Build()
    {
        var open = UseState(false);
        return new HStack(VerticalAlignment.Center, 2f)
        {
            FieldEditors.Text(Field, Edits).Frame(maxWidth: UiExtensions.Infinity),
            EditorLook.IconButton(IconName.ChevronDown, 12f, 20f, FieldLook.Height, $"Pick {Field.Label}", Environment.Theme.Colors, () => open.Value = true).Id("pick:" + Field.Path),
        }
        .Popover(open.Value, () => open.Value = false, new NamePicker(Edits, Field.Schema, open, json => Edits.Set(Field, json)) { Now = JsonValues.TextOf(Field.Value) });
    }
}

/// <summary>What the popup to pick a name from holds: a box to search in over the names that fit.</summary>
/// <param name="Open">Whether the popup shows, which a pick ends.</param>
/// <param name="OnPick">Takes the JSON of what was picked, which is null for none.</param>
internal sealed record NamePicker(FieldEdits Edits, FieldSchema Schema, State<bool> Open, Action<string> OnPick) : UiView
{
    private const float Width = ModelPreview.Width;
    private const int MostRows = 10;

    /// <summary>The name the field has now, or null for none.</summary>
    public string? Now { get; init; }

    protected override UiView Build()
    {
        // The names are looked for once, as the popup opens.
        var names = UseState(Edits.Subject.Names(Schema)).Value;
        var query = UseState("");
        var reached = UseState<string?>(null);
        string[] words = query.Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        string[] found = [.. names.Where(name => words.All(word => name.Contains(word, StringComparison.OrdinalIgnoreCase)))];
        if (Schema.AllowsNull && words.Length == 0)
        {
            // An empty name is none.
            found = ["", .. found];
        }

        // The model of the name the mouse or the arrows came to last, or of the one Enter would pick, or else the one there is.
        string? model = found.Contains(reached.Value) ? reached.Value : words.Length > 0 ? found.FirstOrDefault() : Now;

        return new VStack(HorizontalAlignment.Leading, 8f)
        {
            FieldLook.Small(
                new TextField("Search", query.Value, Search)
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
            Schema.IsModel && names.Count > 0 && Edits.Preview is { } preview ? new ModelPreviewView(preview, model) : null,
            found.Length == 0
                ? EditorLook.Note(names.Count == 0 ? Nothing() : "Nothing matches.").Id("name-empty")
                : new ScrollView { new LazyVStack<string>(found, name => new NameRow(name, () => reached.Value = name, () => Pick(name)).Id("name:" + name), NameRow.Height) }
                    .Frame(maxWidth: UiExtensions.Infinity, maxHeight: Math.Min(found.Length, MostRows) * NameRow.Height, alignment: Alignment.TopLeading)
                    .Id("names:" + query.Value),
        }
        .Frame(width: Width, alignment: Alignment.TopLeading);

        void Search(string typed)
        {
            query.Value = typed;
            reached.Value = null;
        }
    }

    private string Nothing() => Schema.IsModel
        ? "The project has no models in its content folder."
        : $"There are no records in {(Schema.To.Count == 0 ? "a catalog this can name" : Wording.Listed(Schema.To))}.";

    private void Pick(string name)
    {
        Open.Value = false;
        OnPick(name.Length == 0 ? "null" : JsonValues.Text(name));
    }
}

/// <summary>One name in the list.</summary>
/// <param name="OnReach">Called when the mouse or the keyboard's highlight comes to it.</param>
internal sealed record NameRow(string Name, Action OnReach, Action OnPick) : UiView
{
    public const float Height = 24f;

    protected override UiView Build()
    {
        var theme = Environment.Theme;
        var colors = theme.Colors;
        string label = Name.Length == 0 ? FieldLook.None : Name;
        bool hovered = false;
        var focused = UseState(false);
        var at = UseState((Hovered: false, Focused: false));

        // The body is made here and not by Super, so what it's told is read by this view too, which is then built again
        // when that changes.
        var body = new Pressable(
            look =>
            {
                hovered = look.Hovered;
                return new Text(label)
                    .FontSize(12f)
                    .Foreground(Name.Length == 0 ? colors.MutedForeground : colors.Foreground)
                    .LineLimit(1)
                    .Padding(FieldLook.Inset, 0f)
                    .AsRow(Height, selected: false, hovered, colors)
                    .CornerRadius(theme.RadiusSmall);
            },
            OnPick).Body;
        TellFocus(body, focused);

        var was = at.Value;
        at.Value = (hovered, focused.Value);
        if ((hovered && !was.Hovered) || (focused.Value && !was.Focused))
        {
            OnReach();
        }

        return body.Semantics(UiRole.Option, label);
    }

    /// <summary>
    /// Has Super say in a state whether the keyboard is at something that's clicked, as it does for a text field. The
    /// types it keeps that in aren't public, so this finds them by name, as <see cref="LeavableField"/> does.
    /// </summary>
    private static void TellFocus(UiView body, State<bool> focused)
    {
        var keys = body.GetType().GetProperty("Keys")!;
        object told = Activator.CreateInstance(keys.PropertyType)!;
        keys.PropertyType.GetProperty("Focused")!.SetValue(told, focused);
        keys.SetValue(body, told);
    }
}
