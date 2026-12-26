# Surviving upgrades

Part of the [Super Editor plan](editor.md).

A new editor must open an old project without breaking it, which is where Unity fails most often.

The work here isn't started: there is no `migrate`, no fixture project from an earlier release, and no old names for commands.

Some of the rules hold already, from how the editor is built. Opening a project changes none of its records or scenes, and no file has a format version. The one thing in the content that is written without being asked for is the schemas, which the game writes again when its code has changed. An edit changes only the lines of its own value, so keys the editor doesn't know stay as they are, and a text field with an unknown hint is still a text field. One bad file doesn't stop the project from opening. The `.super-editor` folder can be deleted, and only the history goes with it. The settings and what is folded are kept in the person's own folder, and Super puts a broken file of those aside and starts from the defaults. The game's own code never runs in the editor, and a plugin that needs it isn't loaded.

One rule doesn't hold yet: a record that can't be parsed shows what is wrong and on which line, but not its text. How the editor does with files from an older or a newer Super isn't known, as no test tries that. Thumbnails are kept by the hash of what they're made of and the editor's version, and deleting them is safe. There are no indexes or saved window layout yet, so the rules for those have nothing to hold for.

- Nothing is migrated on open. The editor reads the files of older Super versions as they are.
- No file carries a format version. The Super version the project pins says which formats its files are in, so nothing is added to the game's files.
- Upgrading is an explicit `migrate` command, run after the project moves to a newer Super. It has a dry run that prints the diff, so git shows what an upgrade did and can undo it.
- What the editor doesn't understand survives a save untouched: unknown keys, unknown `x-super` hints. An unknown hint falls back to a plain string field.
- A record the editor can't parse opens as raw text. One bad file never stops the project from opening.
- The schema is the only contract between editor and engine. The project pins its own Super version, and the editor supports a range of schema versions, so a new editor opens an old project and an old editor opens a newer one with some fields degraded.
- A fixture project from every release is kept in the repo. A test opens each with the current editor, runs `--describe`, saves, and checks for no errors and no byte diff.
- Any cache is disposable: thumbnails and indexes are keyed by content hash and editor version, and deleting the folder is always safe. A corrupt layout file is reset, not reported as an error.
- The game's own code never runs inside the editor. The one exception is a field editor plugin, which the editor loads. It is built against the small interface assembly described in [editor.md](editor.md), not against the editor's insides, and that is what keeps an editor update from breaking it. A plugin built against interfaces older than the editor still supports can stop loading, and that is the risk this choice takes.
- Previews use the editor's Super, not the project's, so they are approximate. The child-process game in [live-game.md](live-game.md) is the true view.
- Commands are an API that agent scripts depend on. A renamed command keeps its old name as an alias with a warning for at least one release, which is the one exception to "one way to do each thing".
