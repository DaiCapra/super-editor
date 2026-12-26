# Live game

Part of the [Super Editor plan](editor.md). Running the game beside the editor and looking inside it.

Running the game is done. Play builds it when its sources have changed and starts it as a child process in a window of its own, as the project's `launcher.json` says. Stop ends it, and Record has it save a video of itself. What the build and the game print goes to the log panel. Inspecting the running game is done too: the Game tab lists its entities, with the components of the selected one in the properties, where they can be changed, the scene view shows them from its own camera, and the title bar has Pause and Step. "Run this scene" starts the game in the open scene. It needs a game built with a Super that has the link, which `main` has and the released 4.4.0 hasn't; see [game-link.md](game-link.md).

- Run the project's game as a child process next to the editor. Saving a JSON file already reloads its catalogs in a running game.
- Stream the game's log into the bottom panel.
- The game is its own process, so it can run on either GPU backend.
- Inspect the running game: its entities and their components, and change them. The link this goes over has its own plan, [game-link.md](game-link.md).
