# After changing the editor

1. Stop the running editor, which locks the build: `Stop-Process -Name SuperEditor -ErrorAction SilentlyContinue`
2. Rebuild it: `dotnet build src/SuperEditor -c Release`
3. Leave it closed when you're done. Don't start it again unless asked.

# Seeing the editor

Take a picture with `--screenshot`, which draws with the real renderer and never shows a window.
Don't open the editor or a game in a window to check something, as that takes the keyboard from whoever is working, and never capture the desktop.

```
dotnet run -c Release --project src/SuperEditor -- samples/crypt --select door/handle --ticks 30 --size 1600x900 --screenshot shots/handle.png
```

The project to open comes first. Without one, the picture is of the projects window, which lists what `--user-data <folder>` has in its `KeptProjects.json`. These options say what the picture shows:

| Option | What it shows |
| --- | --- |
| `--select door/handle` | That entity selected |
| `--tab props/torch.prefab` | That scene or prefab too, in a tab of its own that's in front |
| `--view top` | The scene from that side: `perspective`, `top`, `bottom`, `front`, `back`, `left` or `right` |
| `--camera <entity>` | The scene through that entity's camera |
| `--draw wireframe` | The scene drawn that way: `shaded`, `wireframe`, `shaded-wireframe` or `unlit` |
| `--handle rotate` | That handle: `move`, `rotate` or `scale` |
| `--show-record items/axe` | The records, with that one selected |
| `--show-files models` | The files, with that folder open or that file selected |
| `--show-game` | The Game panel |
| `--log`, `--problems`, `--tasks` | The log, the problems or the background tasks |
| `--float files` | That panel floating over the others |
| `--settings camera` | The settings window on that page |
| `--palette "scene set"` | The command palette with that typed in it |

Give it `--ticks 30` or more, as thumbnails fill in one by one.
When something is still missing from the picture, give it more.

# Issues

Give every new issue labels when you create it. Run `gh label list` first and pick from what's there; don't make new labels.

- One type: `bug` for something that's broken or wrong, `enhancement` for a new feature or an improvement, `performance` when it's slow or uses too much memory, `documentation` when only the text needs to change.
- Plus every area it touches:
  - `scene-view`: the scene's picture, its camera, handles and icons.
  - `panels`: the hierarchy, properties, log, settings, palette, docking and title bar.
  - `content`: scene files, records, the content browser and content checks.
  - `play`: building and running the game.
  - `live-game`: showing and changing the running game's entities.

For example, a slow hierarchy gets `performance` and `panels`.
Title the issue with what goes wrong or what is wanted, not with the fix.

A problem in the engine itself goes to `Artmann/super`, with labels from `gh label list -R Artmann/super`.
Describe it as any game would meet it, as nothing in that repo mentions the editor.

# Commits

Write the message as one plain sentence that says what the change does, such as `Show the open scene's name in the title bar`. Don't use prefixes such as `feat:`. Don't list Claude as an author and don't add Co-Authored-By lines.

# Pull requests

Pull requests go to `main`. Title them as commits are written.

Keep the description short: what changed and why, how it was tested, and what it still can't do, under "Not yet".
Name the plan in `plans/` it's part of, and the pull request in `Artmann/super` it needs, when there is one.
Don't add a "Generated with Claude Code" line.

**When a change shows on screen**, show it in the PR:

- Take the shots with `--screenshot`, as in "Seeing the editor", from `samples/crypt` when it can show the change. Use the same project, options, `--ticks` and `--size` for before and after, so they compare.
- Say in the PR how many validation messages the shots gave. Each run prints it.
- Crop to the part that changed, and crop before and after the same way so they line up.
- Save them in `shots/`, which git ignores.
- Put them in the PR with the `before-and-after` skill, which lays each pair side by side under a label. It needs GitHub CLI 2.99 or later.
- Look at every picture before posting it, and check that its label is true.

**When nothing on screen changes** (commands, file handling, tests, plans), skip the pictures.

# Running tests

While working, run the tests of the part you touched, and all of them before committing:

```
dotnet test tests/SuperEditor.Tests -c Release --filter "FullyQualifiedName~SuperEditor.Tests.SceneView"
dotnet test tests/SuperEditor.Tests -c Release
```

Build and test by project, not with `SuperEditor.slnx`: when `Super.local.props` links the engine's source, the solution builds the engine in Debug.

Tests that keep a time budget, such as those in `Speed/`, can fail when the machine is busy. Run a failing one alone before believing it, and don't raise its budget to make it pass.
CI runs them without holding them to their time, so run them here when a change could make something slower.

# Writing tests

- **Prove every test can fail.** Break the code on purpose, watch the test fail, then put it back. A test that passes either way is worse than none.
- **Test the real thing.** Start the editor with `Editor.Start`, give it real files with `TempProject`, and use it as a person would: click, type and press keys, then check what shows or what the file says. Use `NotingRunner` only when the question is which command was sent.
- **Leave the sample alone.** Tests may read `samples/crypt`, but only write in a `TempFolder` or `TempProject`.
- **Never check that nothing happened after a fixed sleep.** Wait for what you expect, with a limit on how long.
- **Don't check an order that nothing promises.** Builds, thumbnails and file watching finish in any order. Compare sorted results.
- **Checking an order with `IndexOf` passes when the first item is missing.** Check that both were found first.
- **Work the expected value out by hand.** Don't copy the formula or the constants from the code.
- **Check the message, not only that it failed**, as the message is what the person sees. Use `Assert.Throws<T>` for the exact type.
- **Test text with numbers under a culture with a decimal comma**, such as `da-DK`, and put the culture back afterwards.
- **Names must say what is checked.** A test called "Reads every option" must read every option.
- **Rebuild instead of `--no-build`** before trusting a result, because an old build can pass.
