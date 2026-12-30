# Live game

Part of the [Super Editor plan](editor.md). Running the game beside the editor and looking inside it.

Running the game is done. Play builds it when its sources have changed and starts it as a child process in the Game tab, as the project's `launcher.json` says. Stop ends it, and Record has it save a video of itself. What the build and the game print goes to the log panel. Inspecting the running game is done too: the hierarchy also lists the entities that only the game has, quieter than the scene's own, with their components in the properties, where they can be changed in the game. A field of the scene's own entity says what the game has now, when that differs, such as "now 4". The scene view shows the game from its own camera while it plays, unless its badge is clicked, and the title bar has Pause and Step. It needs a game built with a Super that has the link, which `main` has and the released 4.4.0 hasn't; see [game-link.md](game-link.md).

## Building for Play

Measured on the crypt on 2026-12-27, from Play to the game being started: about 1.1 s when only content changed and 1.7 s when only code did. An ordinary `dotnet build` took 4 to 6 s for either.

- Only what changed is built (`Play/BuildPlan.cs`). Content alone is only cooked. Code builds its project and the libraries after it in `launcher.json`, without the engine. A change of the engine or of a project file builds everything, and so does a quick build that fails.
- The editor builds in `bin/editor` in the game's folder, where nothing else builds, about 500 MB for the crypt. The game runs from a copy in `bin/editor/run`, so it plays on while the next one is built, and for good when that fails. Its saves stay in `bin/Debug/<framework>/saves`, for a game that reads `<NAME>_SAVE_FOLDER` as the launcher's do.
- Two seconds after a change the game is built ahead of Play (`Play/BuildAhead.cs`), while the editor is in front. While the game plays only content is cooked. The setting is "Build ahead of Play".
- Once it's built and nothing has changed for four seconds, the game is started out of sight and waits after its first tick (`Play/GameStandby.cs`), so Play only shows it. On the crypt, on 2026-12-30, that took 0.1 to 0.3 s from Play to the game playing, and 2.1 s without. It's muted, and frozen once it has settled, so it costs memory and no more: about 900 MB, and 570 MB on the graphics card, for a small game. A change ends it, and the next is started once that's built. The setting is "Keep the game loaded". It needs the link and the Game tab, so it's Windows only.
- The next game is readied beside the one that plays, half a second into it. It takes about three seconds, and after that Stop and Play again took 0.45 s in a small game, of which 0.35 s is the old game closing. It's told to use Vulkan when the one that plays does, as it would otherwise take that one's unfinished start for a crash. It runs at normal priority: at a lower one it took three times as long to load beside a game. That costs the memory of a second game. It's given up, and the game loaded afresh, when the saves or the settings changed since, as a game reads those while it loads. The settings are looked for in the user data folder with the project's name; without one, the next game is only readied after Stop.
- Stop asks the game to close and kills it only after three seconds. A killed game doesn't keep the pipelines it built, and one killed in its first five seconds starts on another graphics driver the next time.
- The Tasks window in the bottom right corner shows builds, checks and how each ended. The word in the status bar shows it and puts it away.
- The commands `defender exclude` and `defender include` have Windows Defender leave out the folders a build uses, or look at them again. Windows asks first.

## The Game tab

The game has a panel of its own, Game, which starts as a tab beside Scene. Ctrl+1 and Ctrl+2 show the two. It can be moved like any other, as [docking.md](docking.md) says.

- Game shows the running game as its player sees it. It's the game's own window, which the game puts inside the editor's as `--parent-window` asks (`Play/GameHost.cs`), so nothing of the picture is drawn again or sent over.
- Play brings the tab up and gives the game the keyboard. What was there before comes back when the game ends, unless someone chose a tab meanwhile. A click in the editor takes the keyboard, and a click in the game gives it back.
- The panels beside it stay, so the hierarchy, or a record's form can be used with the game in view. Choosing Records or Files, or opening another scene, shows that in the middle.
- Windows shows a window inside another over everything the other draws. So the game hides for as long as a menu, a picker, the palette or the settings are open, and plays on. Super doesn't say when a menu is open; `PopupWatch.cs` tells it from where the mouse is. A tooltip is cut off where it reaches over the game.
- The editor and the game both have GLFW, and a game inside another GLFW window crashes when it looks for events, as it follows a pointer of the other program. `Play/GlfwMark.cs` says how that's kept from happening. It would be better solved in Super.
- "Play in the Game tab" in the settings turns it off, and then the game opens a window of its own. It always does on Linux and macOS, where Super can't put it inside another.
- A video ends when the game's window changes size, which it now also does when the log opens or the editor's window is resized.
- Not built: what the scene's own camera sees while no game plays, a fixed size or shape for the picture, and filling the screen with it.

## What it set out to do

- Run the project's game as a child process next to the editor. Saving a JSON file already reloads its catalogs in a running game.
- Stream the game's log into the bottom panel.
- The game is its own process, so it can run on either GPU backend.
- Inspect the running game: its entities and their components, and change them. The link this goes over has its own plan, [game-link.md](game-link.md).
