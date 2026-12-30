# The shell

Part of the [Super Editor plan](editor.md). The first thing built: the command layer, the window layout and the tools every later part uses.

This part is done, but for a few things in the window. The commands, `--do`, `--commands`, `--describe` and `--as`, which says who the author is, all work, with `undo` and `redo` on the journal on disk. The two tests of the commands below are there. The window has its layout, with the log or a list of problems along the bottom, and Ctrl+P or F1 opens the command palette. `check` and `schemas refresh` are done, and their engine work is merged in `super`. The editor also runs `schemas refresh` by itself once the game's code has changed. The tests in `tests/SuperEditor.Tests/Speed` hold the start and an edit to the speed budget. They have no window and no GPU, so they time the editor's own work.

The project's files are a panel too, as [content-browser.md](content-browser.md) says. The panels can be moved, floated and sized, as [docking.md](docking.md) says. Still open: there is no menu bar, which `Super.Ui` doesn't have yet.

- The command layer first: a registry of named commands, `--do`, `--commands`, `--describe`, and `undo` and `redo` built on it with the journal on disk. Each command has an author and names its target, as [commands.md](commands.md) says.
- A test runs the same commands on two copies of a project and checks the bytes match.
- A test runs every registered command that changes something, undoes it and checks the project's bytes are back as they were.
- The layout to start with: project tree on the left, document in the middle, properties on the right, log at the bottom.
- Needs in `Super.Ui`: tree view, menu bar with submenus.
- Open a project folder from a command-line argument. Without one, the editor starts with the projects window: the projects opened before, a search field, and a button that adds one with Windows' folder dialog. Opening one starts an editor of its own on it. The folder in the title bar and Ctrl+Shift+O go back there. Still open: making a new project, and a folder dialog on a Mac.
- A command palette: press a key, type a few letters and pick any command from the list. It is built from the command registry, so a new command shows up in it with no extra work. It finds the project's files and records too.
- A `check` command that scans the whole project and prints every problem as `file:line: problem`: a reference to a record that doesn't exist, a missing model, a value its schema doesn't allow. It exits with an error code when it finds any, so CI can run it and an agent can run it after its edits.
- `check` uses Super's own validator, the one the game uses when it loads content, so the editor and the game never disagree about a file. The editor has no second validator.
- `schemas refresh` builds the game and has it write its schemas and exit. The editor runs it by itself when it sees the schemas are missing or older than the code, and says so in the log. It covers record types that come from packages too.
- Engine work in `super` for both: a way to start a game so that it writes its schemas, checks its content, prints the problems and exits without opening a window. It is presented as a content check for CI, which any game can use.
- The startup and edit time tests from the speed budget, from the first commit.
