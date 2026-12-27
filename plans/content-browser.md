# Content browser

Part of the [Super Editor plan](editor.md). How project files are viewed and found.

This is done, but for the few things at the end of the list. The code is in `src/SuperEditor/Browser/`, quick open in `Palette/`, and the commands in `Commands/`.

- The Files tab, beside Hierarchy and Records, shows the `content` folder: its folders as a tree on the left, what's in one in the middle, and the selected file on the right. What starts with a dot, such as `.schemas`, is left out, as the engine leaves it out too.
- The slider goes from a list to big tiles, and the size is remembered. The buttons ask for one kind of file or several, and then the files in the folders under the open one show too.
- Thumbnails: textures, models, and the model a record names. They're made in the background, only for what's near what shows, and kept in `.super-editor/thumbnails`, up to 100 MB. The GPU's pictures can't be read back, so a model is drawn by a small rasteriser on the CPU, `ThumbnailModel.cs`. Raise `ThumbnailCache.Version` when pictures are made another way.
- Models show as the game's last build cooked them. One that no build has yet keeps the drawing of its kind.
- Preview: a texture, a turning model, or a sound with Play and Stop on the right, and large with Space, Enter or a double click. A sound plays as music, which is the one thing the engine can stop.
- A record's form shows beside the files, and stays while the person goes through the folders. A model, a texture, a sound or a record can be dropped on a field that names one, or on a list of them. Each drop is one command.
- Quick open: Ctrl+P or F1 finds files and records along with the commands. A scene or a record opens where it's edited, and anything else shows in the Files tab.
- `rename` and `move` work on any one file. They change the records, scenes and `$schema` paths that name it, take its cook settings along, and list the lines of code that still have the old name. A file is moved, not copied into the journal, so undo gives back whatever is in it then.
- `--show-files models/axe.glb` starts the editor there, such as for a screenshot.

Still open:

- Moving a whole folder. It's refused now.
- `rename` and `move` from the Files tab itself. They're commands only, so they're run from the palette or by an agent.
- Dragging a file into the scene view to place it.
- `move` and `rename` read every content file, which takes 0.2 to 0.35 s with 2,000 records. That's over the 100 ms of the speed budget.

The rest of this page is the plan as it was.

It takes the best part of four apps: quick open from VS Code, thumbnails with filters from Unreal and Unity, space to preview from Finder, and real folders from Godot.

- Tree of the project's `content` folder, with catalogs, models, textures, sounds and fonts. It shows the folders exactly as they are on disk: no virtual paths, no extra file beside each asset.
- Folders on the left, and the selected folder's contents as a grid on the right. A slider goes from a compact list to large thumbnails.
- Buttons filter the grid by type: models, textures, sounds, scenes, records.
- A record shows a picture of its model where it has one, so `items/axe` looks like an axe and not like a file.
- Thumbnails are a cache in the editor's ignored state folder, keyed by content hash and editor version, as [upgrades.md](upgrades.md) says. They are made in the background, so a big folder never holds up the speed budget.
- Quick open: the command palette from [shell.md](shell.md) also finds files and records by part of their name. One box for both: a name opens it, a command runs it.
- Preview pane: an image, a model turning in an inner game, a sound with a play button. Space shows the selected file's preview large, and space again closes it.
- Drag a file out of the browser: onto a field in the form to set it, or later into the scene view to place it. Each drop is one command.
- Not taken: Unreal's collections and Unity's labels, which organise files in a second way beside folders. Nor Unreal's pop-up drawer, as the Files panel can dock under the scene view.
- `move` and `rename` commands that rewrite every `Ref<T>`, model name and `$schema` path pointing at the file, and report what they changed. They don't change C# code. A call such as `content.Model("farm/sheep.glb")` still has the old name, so they list every line of code that mentions it, as `file:line`.
