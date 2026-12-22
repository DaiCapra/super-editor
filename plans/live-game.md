# Live game

Part of the [Super Editor plan](editor.md). Running the game beside the editor and looking inside it.

- Run the project's game as a child process next to the editor. Saving a JSON file already reloads its catalogs in a running game.
- Stream the game's log into the bottom panel.
- The game is its own process, so it can run on either GPU backend.
- Inspect the running game: its entities and their components, read-only at first. This needs a link from the game to the editor, which Super doesn't have: `docs/debugging.md` covers debug drawing only. The link has its own plan, [game-link.md](game-link.md).
