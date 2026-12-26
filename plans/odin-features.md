# Odin-like features

Part of the [Super Editor plan](editor.md). What Unity's Odin Inspector adds to the Inspector, and how the editor gets the same. It builds on [record-form.md](record-form.md), which plans the basic form.

## The main idea

In Odin, a programmer puts attributes on C# fields and the Inspector becomes a good form with no editor code. Here it works the same way, with one more step: the game writes the attributes into its schema, and the editor reads the schema.

```csharp
public enum ItemKind { Tool, Food }

public record Item(
    string Id,
    [property: Group("Looks")] ModelRef Model,
    ItemKind Kind,
    [property: Range(0, 10), Unit("hp"), ShowIf(nameof(Kind), ItemKind.Tool)] int ChopPower = 1);
```

```json
"chopPower": {
  "type": "integer", "default": 1, "minimum": 0, "maximum": 10,
  "x-super": { "unit": "hp", "showIf": { "field": "kind", "is": ["tool"] } }
}
```

- The editor never loads the game's assembly, so everything an attribute says must be plain data. An attribute can name a field and a value, but not a C# expression or method for the editor to run.
- Where JSON Schema has a word of its own, such as `minimum` or `description`, that is used, so VS Code and agents benefit too. The rest goes under `x-super`.
- The attributes follow the same rule: .NET's own `Range` and `Description` are used, and Super adds its own only where .NET has none.
- `x-super` is an object, so one field can have several hints. What a field holds is one of them, `kind`, as [record-form.md](record-form.md) says.
- The same form draws catalog records and scene components, so each feature is built once.
- An unknown hint is ignored and kept, as [upgrades.md](upgrades.md) says.

## What to take

| Odin | Here | Stage |
| --- | --- | --- |
| `PropertyRange`, `MinValue`, `MaxValue` | `Range`: limits on the number field, with a slider when both ends are set | 1 |
| `Required` | Nothing new: a field with no default is already required, and the form marks it | 1 |
| `PropertyTooltip`, `LabelText`, `SuffixLabel` | Description, label and unit | 1 |
| `AssetSelector`, `ValueDropdown` | Pickers for models, `Ref<T>` and enums, with search | 1 |
| `ShowIf`, `EnableIf` | `ShowIf` on another field's value | 3 |
| `BoxGroup`, `FoldoutGroup`, `TabGroup` | `Group`: one foldable section per name | 3 |
| `ListDrawerSettings` | Lists: add and remove, done in stage 1; drag to reorder, fold | 3 |
| `TableList` | A list of small records as a table, edited in its cells | 3 |
| `InlineEditor` | A reference unfolds to edit the record it points at | 3 |
| `OdinMenuEditorWindow` | A catalog window: records on the left, form on the right, and a table of the whole catalog | 2 |
| `ValidateInput`, Odin Validator | Rules and fixes in `check` | 4 |
| Polymorphic fields | A type picker for a field that can hold several record types | 5 |
| `Button` | A button that calls a method in the running game | 5 |

## Stages

### 1. Fields that know what they are

This stage is done. The engine's part is merged in `super` (#530). The editor has the sample catalog, the commands `set` and `unset`, the list of records, and one form for records and the transform, with fields for numbers, text, toggles, enums, vectors, models and references. Lists came early: items can be added, edited and removed. A dictionary is rows of a key and its value, and is sent whole too. The model picker shows the model turning, as the game's last build has it. A list is sent whole, so no command needs a position, and the items that stay keep their lines and comments.

- Engine: hints for `ModelRef`, `Rig`, `Ref<T>`, `Curve`, `Spline` and `Vector3`. Today the first three are written as a plain `string`.
- Engine: read attributes when writing a schema. A record's attributes can sit on the property or on the constructor parameter, so both are read.
- Engine: the validator enforces `Range`, so the game, `check` and the form agree.
- Editor: a registry that picks a field editor from a field's schema, as "Open for extension, closed for change" in [editor.md](editor.md) asks. The transform's fields move onto it, so there is one form and not two.
- Editor: number, text, toggle, enum, vector, model and reference fields. A default value shows muted, and "Reset" removes the key from the file.
- The sample project has a small catalog of items, `content/items`, to edit and test with.
- Done when that catalog can be edited with no field shown as raw JSON, except curves and splines.

### 2. Whole catalogs

This stage is done. While the records show, the catalog is a table in the middle of the window, where the scene view is otherwise. The table shows values and the form beside it edits them: with several records selected, the form shows what they have in common, reads "Mixed" where they differ, and sets a field in all of them. The commands are `add`, `copy`, `rename` and `remove`, and `set`, `unset` and `remove` also take a list of records, such as `set ["items/axe", "items/torch"] weight 2`. The cells of the one selected record are typed in where they are, when the field fits on a line, and a "Columns" menu chooses which columns show, which is kept with what's folded.

- The catalog table: one row per record, one column per field, with sorting and filtering. This is where balancing happens, such as every item's price side by side.
- Setting one value on many selected records is one command with one undo.
- New, duplicate, rename and delete a record. Rename uses the `rename` command from [content-browser.md](content-browser.md), so references follow. It lists the lines of code and scenes that still say the old id, and `remove` refuses while another record names the one to delete.

### 3. Forms that are quick to read

This stage is done. The form has groups, `ShowIf`, folding of groups, lists and objects, and lists whose items move by dragging or from a menu, with their comments. What's folded is kept in the person's own folder, for a whole catalog at once. A list of objects with up to three fields that each fit on one line is a table. It shows as forms instead when the file has something in it that no column is for. A reference unfolds to a form of the record it names, and which ones are open is only remembered until the editor closes. The engine's `Group` and `ShowIf` are written, and the sample's schema has both by hand. A reference in a cell of such a table unfolds under its row.

- `ShowIf` hides a field but never deletes its value. A hidden field with a value in the file is noted at the bottom of the form, so nothing in a file is invisible.
- A field with `ShowIf` must have a default, or a file could miss a required field the form doesn't show. Writing the schema fails with a clear message otherwise.
- Which groups are folded is the editor's own state, not the project's.
- Each list action is one command with one undo. It sets the whole list, so it keeps the rule in [commands.md](commands.md) that a command never depends on a position.
- An unfolded reference says which file it edits and how many records use it, since the change reaches all of them. It unfolds one level.

### 4. Rules and fixes

The commands `check` and `schemas refresh` are done: they build the game when it changed, run it with `--check-content`, and print each mistake as `file:line: problem`. In the window the mistakes show beside their field and in a list of all problems. The sample has a small game to try them with. The rules in C# are done too, and the sample has two. The editor runs `schemas refresh` by itself once the game's code has changed, when someone is at its window and no game plays, and a setting turns that off.

The fixes are done in the list of problems: a problem with a fix has a Fix button, which runs the command and has the content checked again by itself. `check` prints the command under the problem, and both rules of the sample have one.

`check` covers scenes too. A game on a Super that reads scenes says what's wrong with them, what a component holds included, and the editor adds nothing. With an older Super, or no game, it's the editor's own reader: a file that can't be read, a name or a component written wrong or twice, a placed scene that doesn't exist, and a scene that places itself.

The Fix button also shows beside the field in the form. Still open: a Fix button for a problem in a row of a list's table or under a folded group, and forms for what scenes hold, which the engine's schemas now make possible.

- Rules in C#, in the game: an `IContentRule<Item>` added to a catalog gets each record and reports problems. One that needs other catalogs takes them in its constructor. They run in the game process that `check` starts, never in the editor. Problems show beside their field and in a list of all problems.
- A problem can carry a fix, written as an editor command. One click runs it and one undo takes it back. An agent sees the same command in `check`'s output.

### 5. Later, once something needs it

- Fields that hold one of several record types, using .NET's own `JsonPolymorphic` and `JsonDerivedType`. The game's validator doesn't handle them yet.
- Buttons, over the link in [game-link.md](game-link.md): a method marked `[EditorButton]` runs in the game, such as "give me this item". Disabled when no game is running.

## What not to take

- Odin Serializer. It exists because Unity can't save dictionaries, interfaces and the like. Super's content is already JSON, read by .NET.
- Expressions in attributes, such as `[ShowIf("@health > 5")]`. The editor would need a C# interpreter, and an agent or VS Code couldn't read them.
- Odin's 100+ attributes. Start with `Range`, `Description`, `Label`, `Unit`, `Group` and `ShowIf`. Add one only when a real game's form needs it. Colours, title bars and nested layouts stay out: the form should look the same everywhere.
- Custom drawers written inside the game. That is what field editor plugins are for, in [record-form.md](record-form.md).

## Checks

- Agents get all of it: the hints are in the schema, and every edit is a command.
- Engine tests: each attribute's schema text, and that the validator refuses a value out of range.
- Editor tests: each field editor changes only its value's lines, and a form with an unknown hint still opens.
- A form with 200 fields and a table with 1,000 records stay within the 100 ms edit budget. Tests in `tests/SuperEditor.Tests/Speed` check both.
- The engine PRs present the attributes as better autocomplete and checking for content files, and don't mention the editor.

## Order

- Stage 1 is part of the record form, [record-form.md](record-form.md), and came with it. Stage 2, the catalog table, followed right after, before the better forms of stage 3, so many records can be balanced early.
- Stage 4 needs `check` from [shell.md](shell.md) and the game process that writes schemas. The buttons in stage 5 need the game link.
- Scene components get the same forms. The engine writes schemas for them now, and it's the next step in [scenes.md](scenes.md).
