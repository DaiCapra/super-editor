# Hand-off: the next parts of the plan

The engine now reads scene files, follows a saved file and has a `Guarded` view, all merged in `super`'s `main`. The scene work in [scenes.md](scenes.md) is built since 2026-12-27. What's next is the build order in [editor.md](editor.md), starting with [packages.md](packages.md).

## Built last

On the editor's `master`, in one commit with two other sessions' work: dragging numbers in the inspector (`src/SuperEditor/Forms/`) and Unity's camera controls (`SceneCamera`, `SceneControls`).

- "Make this a scene", "apply to source" and `scene arrange` (`Commands/SceneExtract.cs`, `SceneApply.cs`, `SceneArrange.cs`, `Play/`).
- A form for several entities, components added automatically, and problems at their field (`Properties/`).
- Handles to turn and scale, for several entities at once, and dropping to the floor. Views from the sides, icons, shapes, and commands to select and aim the camera (`SceneView/`).
- The running game in the scene view (`Live/LiveScene.cs`, `Live/LiveMoves.cs`, `SceneView/SceneSources.cs`).

## Done

All committed and pushed, in both repos.

- Engine (`C:\Data\Super\super`, `main` at `c0928a90`), merged as PRs #557 to #562:
  - Scene files: the format, loader, schema, `--check-content`, `scenes.Go("crypt")`, `scene.Spawn("props/torch", ...)`, `[SceneComponent]`, `scene.Find("door/leaf")`, and the open scene following its file when saved. Code is in `src/Super/SceneFiles/`, docs in `docs/ecs.md`.
  - `Guarded(content, error => view)` in `src/Super/Ui/Guarded.cs`, with a Guards story in the Storybook.
  - Particle text written the same in every language, and the trim analyzer on in Super, Rendition and Super.Physics.
- Editor (`master` at `71b7993`):
  - Field editor plugins (`src/SuperEditor.Fields`, `src/SuperEditor/Plugins/`), built by the editor when its window opens.
  - The editor reads scene files by the engine's rules (`src/SuperEditor/Scenes/WholeScene.cs`).
  - The hierarchy lists what a placed scene holds, and a rename or move follows into the scenes that place it (`Commands/SceneCommands.cs`, `FollowWherePlaced`).
  - Speed tests in `tests/SuperEditor.Tests/Speed/`.
  - The game link, [game-link.md](game-link.md): the hierarchy shows the running game's own entities and the properties change them, Pause and Step, and `scene capture`. The engine's side is merged as #564 and #567.
  - The content browser, [content-browser.md](content-browser.md), with quick open, thumbnails, previews, dragging onto fields, and `move` and `rename` for files.
  - Fields for every component of a scene's entity, with "Add component" and a cross that removes one (`src/SuperEditor/Properties/ComponentSubject.cs`).
  - Taking something out of a placed scene and putting it back, and changing a component inside one, from the properties and the hierarchy (`scene take-out`, `SceneTree.TakeOut`).
  - The models themselves in the scene view, from the game's last build, with Super's own wireframe and unlit views (`src/SuperEditor/SceneView/SceneModels.cs`).
  - Selecting several entities, a scene view toolbar and snapping to a grid. Another session wrote this last part; it was committed here without its tests being run.

## State

- Editor: `master`, with the content browser and new icons in it. There are 2,126 tests. Three `SceneTreeCommandsTests` fail in a working tree whose sample scene has the entity `Hello!`, which was added by hand and isn't committed. Three timing tests with 5,000 entities fail when the suite's parts run side by side and pass alone. The Release build is from the same code.
- Engine: `main`, clean, level with `origin`.
- The editor builds against the engine's source through the git-ignored `Super.local.props`. So does the sample game in `samples/crypt`. A change in the engine is used by pulling its `main`; nothing waits for a NuGet release.
- The real start time (the 3-second budget in `editor.md`) has no fair number. Hidden starts took 11 to 30 s while a game ran on the same machine. With no window a start takes 0.55 s.

## Decisions

- An `animated` in a scene file plays one clip round and round. For states and actions the controller is built in code, so a game gives the entity a component of its own and adds `Animated` when that's added.
- A `Guarded` view that failed stays failed until it gets another `Id`. Don't go back to trying again each frame: the fallback's buttons couldn't be clicked then.
- A body's `kind` must be written in a scene file. `"body": { "mass": 20 }` is a mistake on purpose.
- Rows of entities inside a placed scene or prefab can be selected, since prefabs were built, and changing one changes that copy only. For every copy it's changed in the scene's or the prefab's own file. [prefabs.md](prefabs.md) says how.
- Nothing in the `super` repo may mention the editor: code, comments, docs, tests or PRs. `docs/roadmap.md` there keeps "An editor is not planned".

## Next steps

1. Try the scene work by hand in a window: it was tested without one, and the running game was never connected through a real `--link` start.
2. In the engine, have a followed scene file set only the fields that changed (`SceneFollow`), and add the shape hints. [scenes.md](scenes.md) says why.
3. Build [packages.md](packages.md).
4. Time a real start on a quiet machine: `SuperEditor.exe <project> --profile out.json --frames 1`, several runs, from a copy of the sample.

## Gotchas

- After changing the editor: `Stop-Process -Name SuperEditor -ErrorAction SilentlyContinue`, rebuild in Release, and leave it closed.
- Build and test by project with `-c Release`, never the `.slnx`, while the engine is linked as source.
- Don't open windows that take focus. Use headless tests, `--screenshot` and `--profile`.
- Another session may be working in this repo at the same time. Look at `git status` before staging, and don't clean up files you didn't write.
- Commit and push only when asked, as the configured git user, with no Claude attribution.
- In the engine, run `dotnet roe` before committing: CI fails on new health findings. A type over 20 members or a method over 40 lines fails it.
- Five editor tests (game log, game play, one record fix test) failed once in a full run on a busy machine and passed alone. Run them again before reading anything into it.
- The launcher at `C:\Data\Super\launcher` is for ideas only. The editor doesn't depend on it.

## Pointers

- [editor.md](editor.md): the build order and the decisions that apply to every part.
- [scenes.md](scenes.md): what's open in the scene view and in scene editing.
- [prefabs.md](prefabs.md): prefabs, what's built and what isn't.
- `C:\Data\Super\super\docs\ecs.md`, "Scenes in files": the format the editor must match.
- `C:\Data\Super\super\CLAUDE.md`: the engine's rules for docs, tests, commits and PRs.
- `tests/SuperEditor.Tests/Speed/SpeedBudget.cs`: how the speed tests time things.
