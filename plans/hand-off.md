# Hand-off: the next parts of the plan

The engine now reads scene files, follows a saved file and has a `Guarded` view, all merged in `super`'s `main`. The editor is committed and pushed. What's next is the build order in [editor.md](editor.md), starting with the content browser, after two small chores.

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
  - Selecting several entities, a scene view toolbar and snapping to a grid. Another session wrote this last part; it was committed here without its tests being run.

## State

- Editor: `master`, clean, level with `origin`. The last full test run was before commit `71b7993`: 1,341 passed linked to the engine's source and against the 4.4.0 package. Not run since, and the Release build wasn't redone after it.
- Engine: `main`, clean, level with `origin`. The latest release is still 4.4.0; the 4.5.0 release PR is #521, open.
- The editor builds against the engine's source through the git-ignored `Super.local.props`. The sample game in `samples/crypt` needs that source until 4.5.0 is out.
- The real start time (the 3-second budget in `editor.md`) has no fair number. Hidden starts took 11 to 30 s while a game ran on the same machine. With no window a start takes 0.55 s.

## Decisions

- `Animated` can't be written in a scene file. An animator comes from a controller built in code, so a game gives the entity a component of its own and adds `Animated` when that's added.
- A `Guarded` view that failed stays failed until it gets another `Id`. Don't go back to trying again each frame: the fallback's buttons couldn't be clicked then.
- A body's `kind` must be written in a scene file. `"body": { "mass": 20 }` is a mistake on purpose.
- Rows of entities inside a placed scene can't be selected or changed in the hierarchy. They're changed in that scene's own file.
- Nothing in the `super` repo may mention the editor: code, comments, docs, tests or PRs. `docs/roadmap.md` there keeps "An editor is not planned".

## Next steps

1. Run the editor's tests and rebuild it, since the last commit wasn't tested here: `dotnet test tests/SuperEditor.Tests -c Release`, then stop the editor and `dotnet build src/SuperEditor -c Release`. Done when both pass.
2. Bring the plans up to date. `editor.md` still lists "the scene format in the engine" as step 1 of what's left, and says the editor reads scenes "on a reader of its own". `scenes.md` lines 5 and 105 say the engine work is unmerged on `feat/data-scenes`. All of that is merged. Done when no plan says a game can't load a scene file.
3. Once Super 4.5.0 is released (the user does that): set the package version in `Super.props`, take out the `#if SUPER_SOURCE` round `Guarded` in `src/SuperEditor/Plugins/GuardedEditor.cs`, and let the sample build from the package. Done when the tests pass with `"-p:SuperSource="`.
4. Build the content browser, [content-browser.md](content-browser.md). It's next in the order and was skipped before.
5. Merge the last part of the game link, [game-link.md](game-link.md): setting values in a running game and capturing it as a scene. The engine's side is on the branch `feat/link-set-and-capture`, in the worktree `C:\Data\Super\super-link-set`. The rest of the link is merged, and the editor's side is built. Done when a value typed in the Game tab changes the running sample.
6. Then the rest of [scenes.md](scenes.md). On the editing side: fields for the other components, "add component", "make this a scene", "run this scene". On the view side: showing the models, a box to select, moving several entities at once, rotate and scale handles. A running game that takes in an edit is unblocked now, as the engine follows a saved file.
7. Time a real start on a quiet machine: `SuperEditor.exe <project> --profile out.json --frames 1`, several runs, from a copy of the sample.

## Gotchas

- After changing the editor: `Stop-Process -Name SuperEditor -ErrorAction SilentlyContinue`, rebuild in Release, and leave it closed.
- Build and test by project with `-c Release`, never the `.slnx`, while the engine is linked as source.
- The editor's own code must still compile against the released package. New engine API goes behind `#if SUPER_SOURCE` until that release is out.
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
