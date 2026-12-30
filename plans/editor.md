# Super Editor plan

An editor for Super, built as a Super game with `Super.Ui`, in `C:\Data\Super\super-editor`.

## The plans

Each part of the editor has its own plan, which says near its top what is done and what is still open.

These are built, but for what their plans list as open:

- [shell.md](shell.md): the command layer, the window layout, the command palette and `check`. It came first.
- [record-form.md](record-form.md): the form that edits a record, its visual field editors, the schema hints they need, and field editor plugins. [odin-features.md](odin-features.md) builds on it, with attributes, tables and rules like those of Unity's Odin. Its stages 1 to 4 are built.
- [docking.md](docking.md): panels that dock, tab, float and size anywhere inside the window.

These are partly built:

- [live-game.md](live-game.md): running the game beside the editor. Play, Stop, Pause, Step and Record work, and the hierarchy and the properties show what's inside the running game and change it, over the link in [game-link.md](game-link.md).
- [content-browser.md](content-browser.md): viewing and finding project files. It's done, but for moving whole folders and dragging a file into the scene view.
- [scenes.md](scenes.md): scenes as data files, modelled on Godot's, the scene view, and editing them, also in the running game. It's done, but for a few small things and two that need the engine.
- [prefabs.md](prefabs.md): things to place, such as a torch, apart from the scenes a game goes to. It's done in the editor, and needs the engine's side in `super`'s `main`.

What is left is built in this order:

1. [packages.md](packages.md): NuGet packages and updating Super.
2. Agents in a running editor, the last section of [commands.md](commands.md).

These apply to every part:

- [commands.md](commands.md): every action as a command, undo and redo, and what agents can do.
- [upgrades.md](upgrades.md): how a new editor opens an old project without breaking it.

This one has no place in the order yet:

- [faster-start.md](faster-start.md): building GPU pipelines in the background, so the first start is faster.

## Decisions

- The editor is private for now. `docs/roadmap.md` keeps "An editor is not planned", and the GitHub repo, if made, is private.
- Engine PRs in the public `super` repo present new widgets as game features and don't mention the editor. What the scene work needs from the engine, such as looking inside a running game or pausing it from outside, is presented as debugging tools any game can use.
- The editor is a Super game, so it runs wherever Super runs. Linux waits on Super itself running there.
- The editor and the sample game are built against the engine's source, its `main`, which `Super.local.props` points to. A change in the engine is used by pulling it, and nothing waits for a NuGet release. The released 4.4.0 lacks things they use, such as drawing the window only when something changed, the attributes on fields, `--check-content`, and rules with their fixes.
- It opens a game project folder and edits that project's files. It has no format of its own.
- It never writes a binary file. Everything it saves is text that diffs and merges in git: one record per file, one value per line, no timestamps or generated ids.
- A save changes only the lines of the value that was edited. Comments, blank lines and the order of the keys stay as the file had them. A new key goes where the schema's order puts it, and a new file is written in the schema's order.
- Models, textures and sounds are sources it shows but doesn't change. Their settings go in the text sidecars Super already reads.
- Its own state, such as the window layout and the last open file, is a text file in a folder the project's `.gitignore` leaves out.
- It starts with the JSON content catalogs, and leads with the fields a text editor is bad at: curves, splines, vectors, model references.
- It learns a project's record types from the schemas in `content/.schemas`, not by loading the game's assembly. The one piece of project code it loads is a field editor plugin, as [record-form.md](record-form.md) says.
- It asks for Vulkan outright and stops with a clear message without it. The viewport is an inner game shown with `Image`, which Direct3D 12 can't draw.
- General widgets go into `Super.Ui` in the `super` repo, each with a Storybook page and docs. Editor-only pieces stay in `super-editor`.

## Lessons from Unity, Unreal and Godot

From what people praise and complain about in those editors.

- Text files stay the only state, as the decisions above say. Unreal's binary assets are its most structural complaint, and Godot's text scenes its quiet advantage.
- A test saves a file twice and checks the bytes match, so opening and saving never makes a diff on its own. Another edits one value in a file full of comments and checks that only that value's lines changed.
- Speed is a feature with a budget: the editor opens a project in under 3 seconds, and an edit shows in under 100 ms. A headless test measures both, so a slow change fails. The 3 seconds are for a warm start. The first start on a machine, or after a shader change, took 5 to 34 seconds while the driver compiled pipelines. They are built in the background now, as [faster-start.md](faster-start.md) says, and a first start hasn't been measured again since.
- The property form is the heart of the editor, as the Inspector is in Unity. It gets the most polish of any part.
- The running game's state shows in the editor, which Godot users miss.
- One way to do each thing. No second route is added beside an old one; the old one is replaced.
- A file is never left half written: writes go to a temporary file and are moved into place.
- Moving or renaming a file fixes every reference to it in the project's content. It can't change C# code, so it lists each line of code that still has the old name.

## Open for extension, closed for change

The open/closed principle from SOLID: a new feature is added by writing a new class, not by changing the editor's core.

- The core knows each kind of thing only through a small interface: a command, a panel, a field editor, a file kind with its preview and thumbnail, a `check` rule, a shape drawn in the scene view.
- A feature is a class that registers itself. Adding a curve editor, a new file kind or a new `check` rule changes no existing file.
- The editor's own features register the same way a plugin does. There is no back door for built-in ones, so the interfaces are proven by daily use.
- Menus, the command palette, `--commands` and the `AGENTS.md` section are all built from the registries, so a new feature shows up in each with no extra work.
- The interfaces live in a small assembly of their own, with its own version. A plugin depends on that and nothing else, so the editor's insides can change freely.
- An interface that is published is not changed. A new need gets a new interface beside it, and the old one keeps working.
- A sample plugin built against the oldest supported version of the interfaces is kept in the repo, and a test loads it into the current editor.

## What the editor remembers

The editor starts as the last run left it. This is partly done.

- `EditorMemory` holds everything that's remembered, each thing a plain class with its defaults, kept as a JSON file of its own in the person's own folder. None of it is part of a project.
- A new thing to remember is a class, `memory.Of<T>()` and changes made through `Remembered<T>.Change`. Reading it at the start and saving it need nothing more.
- Every change is saved as it's made, so nothing is lost when the editor is closed or stopped. A save that fails is said once, and the next change tries again.
- Remembered now: the settings, what's folded in the forms and which columns a table shows, the projects that were opened, how the scene view draws, and where the panels are and which show.
- A start-up option that says what shows, such as `--draw` or `--log`, and every `--screenshot`, starts from what's asked for and leaves the memory alone.

Still open: the camera and what's selected in each scene, the scene and the record that were open, the window's size and place, and anything remembered for one project alone, which could be kept in the project's `.super-editor` folder.

## Later, each its own plan

- Tile level editor for `TileLevel` fields.
- Material graph node editor on `Canvas` and `PanZoom`. Graphs only cook at build time today, so live preview needs engine work.
- Panels in windows of their own, such as on a second screen, as the end of [docking.md](docking.md) says. Native file dialogs.
- Shared editing over a network: one editor hosts and owns the files, the others send it their commands, and it applies them in order and broadcasts each one. Last write wins per field. Still to design: a check that every copy starts from the same commit and stays in step, presence (who has what selected), a relay for use outside a LAN, and keeping network commands inside the project folder. It matters most for scene editing, so it comes after that.
- Scene inheritance, where one scene is based on another, as in Godot. Placing a scene and changing values covers most of it.

## Open questions

- None now. The earlier ones were decided on 2026-12-22 and written into the plans they belong to.
