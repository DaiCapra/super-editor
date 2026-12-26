# Commands and AI first

Part of the [Super Editor plan](editor.md).

Most of this is done: the commands for scenes and records, `--do`, `--commands`, an author on every command, and undo and redo on a journal in the project's `.super-editor` folder. A running editor and a `--do` share that journal and a lock file, so there is one history and never two writers at once. The editor reads a file again when something else changes it.

Still open: `--do` doesn't hand its command to an editor that is already open. It changes the files itself, and the open editor reads them a moment later. `select`, `camera frame`, `camera view` and `camera place` are commands, but they need an open editor, so an agent can't run them until `--do` reaches one. Playing, stopping and recording the game and changing a setting aren't commands yet. `--describe` prints the open scene and what the editor's own reader finds wrong with it. It says nothing of the selection or of records, so `check` is the only way to get the mistakes in those. The `AGENTS.md` section, sharing what the person is looking at and the MCP server aren't started.

AI first means coding agents such as Claude Code: an agent can do everything a person can do in the editor, with no one at the mouse, as in Super itself. The editor has no assistant of its own.

- Every editor action is a named command with arguments, such as `set items/axe chopPower 4`. Menus, keys and agents all call the same commands, so nothing is reachable only by clicking.
- Commands run without a window: `super-editor <project> --do "<command>"` prints the result as text and exits. `--commands` lists them all with their arguments.
- When an editor is already open on the project, `--do` hands its command to that editor, which runs it and gives the result back. The person sees the change at once, and there is one writer and one history. With no editor open, a lock file keeps two `--do` runs from writing at the same time.
- State comes back as text: `--describe` prints the open document, the selection and every validation error as `file:line: problem`. The errors are `check`'s result for the open file, so the two never disagree.
- The editor is a Super game, so `--screenshot`, `--script` and headless tests with `run.ShownText` work on it from the first day. Every widget gets a role and an id for tests.
- Files on disk are the only state. An edit writes its file at once, and the editor reloads when an agent changes a file under it. No unsaved buffers to fight over.
- Every command that changes something can be undone and redone. A command records what it changed as it runs, so no command is added without its undo. Commands that only read, such as `--describe`, stay out of the history.
- `undo` and `redo` are commands themselves, so an agent can try an edit, look at the result and take it back.
- The history is a text journal in the editor's ignored state folder, so it outlives the process: `--do "undo"` reverses an earlier `--do`, and a running editor and a headless one share one history.
- Undo looks at the value, not the file. It works when the value is still the one its command wrote. When it isn't, because a person changed the file by hand or another author's command came later, undo refuses and says who changed it. It never overwrites an edit made since.
- Commands are built so they can later be sent between editors, for the shared editing under "Later" in [editor.md](editor.md):
  - Every command and journal entry carries an author, a person or an agent.
  - A command names its target in its arguments, as `set items/axe chopPower 4` does. It never depends on the selection or a position in a list. The UI turns "the selected one" into a name before it calls the command.
  - A command is deterministic: the same command on the same files gives the same bytes on every machine. No clock, random number or machine path goes into what it writes.
  - A command and its result are plain text, so they can cross a process or a network as they are.
  - A drag is a preview that touches no file, then one command when it ends.
  - `undo` reverses the caller's own last command, not the last one anyone ran.
- A running editor shares what the person is looking at (open file, selected record, selected field), so an agent can act on "make this one heavier".
- The editor writes an `AGENTS.md` section for the project that lists these commands.

## Agents in a running editor

- An MCP server in the editor, so Claude Code or another agent can call the commands, read the selection and take screenshots while the person watches.
- Agent edits go through the same undo history as the person's, marked as the agent's.
