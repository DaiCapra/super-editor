# The record form

Part of the [Super Editor plan](editor.md). The form that edits a record, the visual editors for its fields, and the schema hints in the engine that both need.

## Schema hints in the engine

- `ContentSchema.cs` writes `ModelRef`, `Rig` and `Ref<T>` as a plain string, so a schema can't tell a model field from a name.
- Add a hint key to each field, such as `"x-super": { "kind": "modelRef" }` or `"x-super": { "kind": "ref", "to": ["items"] }`. [odin-features.md](odin-features.md) has the rest of the hints, which come from attributes.
- Check how `Curve`, `Spline`, `TileLevel` and enums are written, and hint those too.

## Visual field editors

- Model picker with a turning preview, and a picker for references to other catalogs.
- Curve editor on `Canvas`: drag keys, pick an easing.
- Vector field built from a number field with drag-to-change. The number field goes in `Super.Ui`.
- Spline editor: points dragged in the viewport. This needs picking, so it may slip to later.

## The form

- Build a form from a catalog's schema: text, number, bool, enum, colour, with the visual field editors above for the rest.
- Needs in `Super.Ui`: colour picker, multi-line text field.
- Save changes only the lines of the edited value, as the decisions in [editor.md](editor.md) say, so comments and key order are always kept. It writes through a temporary file moved into place.
- Polish that makes a form quick to use: search across fields, copy and paste of a value or a whole record, reset a field to its default, edit several records at once.
- A project can add field editors of its own for its own types, as a plugin: a small assembly the editor loads. It is separate from the game's assembly, which the editor still never loads.
- A plugin's field editor implements the same interface as the built-in ones and registers the same way, as "Open for extension, closed for change" in [editor.md](editor.md) says.
- Show the validation errors Super already reports for a bad file, beside the field. They come from the one validator that `check` in [shell.md](shell.md) uses.
