# The record form

Part of the [Super Editor plan](editor.md). The form that edits a record, the visual editors for its fields, and the schema hints in the engine that both need.

Most of this is done, as each section says. [odin-features.md](odin-features.md) has the rest of what the form can do.

## Schema hints in the engine

This section is done and merged in `super`. `ModelRef`, `Rig`, `Ref<T>`, `Vector3`, `Curve` and `Spline` each have a hint, and an enum is written as the list of its values. Only `TileLevel` has no hint yet.

- `ContentSchema.cs` wrote `ModelRef`, `Rig` and `Ref<T>` as a plain string, so a schema couldn't tell a model field from a name.
- Add a hint key to each field, such as `"x-super": { "kind": "modelRef" }` or `"x-super": { "kind": "ref", "to": ["items"] }`. [odin-features.md](odin-features.md) has the rest of the hints, which come from attributes.
- Check how `Curve`, `Spline`, `TileLevel` and enums are written, and hint those too.

## Visual field editors

The model picker with its turning preview and the picker for references are done, and a vector has a field to type each of its numbers in. Still open: dragging a number to change it, the curve editor and the spline editor. Until then a curve or a spline shows as the file has it and can't be changed in the form.

- Model picker with a turning preview, and a picker for references to other catalogs.
- Curve editor on `Canvas`: drag keys, pick an easing.
- Vector field built from a number field with drag-to-change. The number field goes in `Super.Ui`.
- Spline editor: points dragged in the viewport. This needs picking, so it may slip to later.

## The form

The form is done for text, numbers, yes or no, enums, vectors, models, references, lists, dictionaries and objects. A field can be reset, several records can be edited at once, and what `check` finds shows beside its field. Still open: a colour picker, text over several lines, a search across fields, and copy and paste of a value or a record. `Super.Ui` has no colour picker yet. Its text field can have several lines, but the form doesn't use that.

Field editor plugins are done. The interfaces are in an assembly of their own, `SuperEditor.Fields`, at version 1.0. A project names its plugin as `fieldEditorProject` in its `launcher.json`. The sample has one in `samples/crypt/src/Crypt.Fields`, and a test loads it into the editor. When a plugin can't be used, the project opens with the editor's own field editors and the log says why.

Plugins have limits for now. Only field editors can be plugins. Several of the editor's own field editors still use the form's own types, for what is being typed, what is folded and the forms inside a field, so a plugin can't do those things. `SuperEditor.Fields` isn't a NuGet package yet, so a plugin is built against the editor's source. The editor builds the plugin itself, in Debug, when its window opens on a project whose plugin was never built or is older than its code, and loads it when the build is done. A run with no window, such as a screenshot, loads what's there. A field editor that throws gives its field to the editor's own, and with Super from 4.5 that also holds for a view it gave that throws when it's described. What a click in a plugin's view throws isn't caught.

- Build a form from a catalog's schema: text, number, bool, enum, colour, with the visual field editors above for the rest.
- Needs in `Super.Ui`: colour picker, multi-line text field.
- Save changes only the lines of the edited value, as the decisions in [editor.md](editor.md) say, so comments and key order are always kept. It writes through a temporary file moved into place.
- Polish that makes a form quick to use: search across fields, copy and paste of a value or a whole record, reset a field to its default, edit several records at once.
- A project can add field editors of its own for its own types, as a plugin: a small assembly the editor loads. It is separate from the game's assembly, which the editor still never loads.
- A plugin's field editor implements the same interface as the built-in ones and registers the same way, as "Open for extension, closed for change" in [editor.md](editor.md) says.
- Show the validation errors Super already reports for a bad file, beside the field. They come from the one validator that `check` in [shell.md](shell.md) uses.
