# Content browser

Part of the [Super Editor plan](editor.md). How project files are viewed and found.

This isn't started, but for `rename` on a record. It changes every record that names it, and lists the lines of code and scenes that may still say the old id. There is no `move` yet, and no `rename` for a model or any other file. The command palette finds commands only, not files or records.

It takes the best part of four apps: quick open from VS Code, thumbnails with filters from Unreal and Unity, space to preview from Finder, and real folders from Godot.

- Tree of the project's `content` folder, with catalogs, models, textures, sounds and fonts. It shows the folders exactly as they are on disk: no virtual paths, no extra file beside each asset.
- Folders on the left, and the selected folder's contents as a grid on the right. A slider goes from a compact list to large thumbnails.
- Buttons filter the grid by type: models, textures, sounds, scenes, records.
- A record shows a picture of its model where it has one, so `items/axe` looks like an axe and not like a file.
- Thumbnails are a cache in the editor's ignored state folder, keyed by content hash and editor version, as [upgrades.md](upgrades.md) says. They are made in the background, so a big folder never holds up the speed budget.
- Quick open: the command palette from [shell.md](shell.md) also finds files and records by part of their name. One box for both: a name opens it, a command runs it.
- Preview pane: an image, a model turning in an inner game, a sound with a play button. Space shows the selected file's preview large, and space again closes it.
- Drag a file out of the browser: onto a field in the form to set it, or later into the scene view to place it. Each drop is one command.
- Not taken: Unreal's collections and Unity's labels, which organise files in a second way beside folders. Unreal's pop-up drawer waits for docking.
- `move` and `rename` commands that rewrite every `Ref<T>`, model name and `$schema` path pointing at the file, and report what they changed. They don't change C# code. A call such as `content.Model("farm/sheep.glb")` still has the old name, so they list every line of code that mentions it, as `file:line`.
