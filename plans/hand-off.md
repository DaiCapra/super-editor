# Hand-off: the next parts of the plan

The engine now reads scene files, follows a saved file and has a `Guarded` view, all merged in `super`'s `main`. The editor is committed and pushed. What's next is the build order in [editor.md](editor.md), starting with the content browser.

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
  - The game link, [game-link.md](game-link.md): the Game tab shows the running game's entities and changes them, Pause and Step, and `scene capture`. The engine's side is merged as #564 and #567.
  - Selecting several entities, a scene view toolbar and snapping to a grid. Another session wrote this last part; it was committed here without its tests being run.

## State

- Editor: `master` at `31548c1`. All 1,438 tests pass linked to the engine's `main` at `844ad481`, and the Release build is from that commit.
- Engine: `main`, clean, level with `origin`.
- The editor builds against the engine's source through the git-ignored `Super.local.props`. So does the sample game in `samples/crypt`. A change in the engine is used by pulling its `main`; nothing waits for a NuGet release.
- The real start time (the 3-second budget in `editor.md`) has no fair number. Hidden starts took 11 to 30 s while a game ran on the same machine. With no window a start takes 0.55 s.

## Decisions

- `Animated` can't be written in a scene file. An animator comes from a controller built in code, so a game gives the entity a component of its own and adds `Animated` when that's added.
- A `Guarded` view that failed stays failed until it gets another `Id`. Don't go back to trying again each frame: the fallback's buttons couldn't be clicked then.
- A body's `kind` must be written in a scene file. `"body": { "mass": 20 }` is a mistake on purpose.
- Rows of entities inside a placed scene can't be selected or changed in the hierarchy. They're changed in that scene's own file.
- Nothing in the `super` repo may mention the editor: code, comments, docs, tests or PRs. `docs/roadmap.md` there keeps "An editor is not planned".

## Next steps

1. Build the content browser, [content-browser.md](content-browser.md). It's next in the order and was skipped before.
2. Then the rest of [scenes.md](scenes.md). On the editing side: fields for the other components, "add component", "make this a scene", "run this scene". On the view side: showing the models, a box to select, moving several entities at once, rotate and scale handles. A running game that takes in an edit is unblocked now, as the engine follows a saved file.
3. Time a real start on a quiet machine: `SuperEditor.exe <project> --profile out.json --frames 1`, several runs, from a copy of the sample.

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
- `C:\Data\Super\super\docs\ecs.md`, "Scenes in files": the format the editor must match.
- `C:\Data\Super\super\CLAUDE.md`: the engine's rules for docs, tests, commits and PRs.
- `tests/SuperEditor.Tests/Speed/SpeedBudget.cs`: how the speed tests time things.
