# Scene and game in step

Part of the [Super Editor plan](editor.md), after [live-game.md](live-game.md) and [game-link.md](game-link.md). Step 4 is built and merged, in `super` as [Artmann/super#604](https://github.com/Artmann/super/pull/604). Step 2 is built and merged in `super` as [Artmann/super#606](https://github.com/Artmann/super/pull/606). Step 1 is built and merged in `super` as [Artmann/super#607](https://github.com/Artmann/super/pull/607), and step 3 is built and merged here. Step 5 is built and merged here. Step 6 is built and merged here, with [Artmann/super#608](https://github.com/Artmann/super/pull/608). Step 7 is built here.

The aim: any edit of the open scene is in the running game within a frame or two, also while it's paused, and never loses what the game has done since. What was tuned in the game can be kept in the scene.

## What's wrong today

| What happens | Why |
| --- | --- |
| An edit takes about 0.6 s to reach the game | The file is saved, `super-cook --watch` waits 100 ms and cooks, the game waits another 100 ms and reads everything again |
| A paused game takes in no edit but a move made in the live view | `LoopTick` reloads content at the start of a tick, and a paused game has none |
| An enemy that's only turned jumps to its start and back, or stays there after a second quick edit or an undo from elsewhere | `SceneFollow` replaces a changed component whole. `AwaitedMoves` guesses when that happened and repairs it, and only while the live view shows |
| Dragging a light's range shows nothing in the game until it's let go | `LiveDrags` and `ComponentSubject.Try` only know transforms |
| A ball with physics falls while it's dragged, and shoots off when it's let go | A dynamic body that's moved jumps there and keeps its speed, and gravity goes on adding to it. The drag only sends a place when the mouse moves |
| Moving a scene with one top entity is sometimes "not saved" though it could be | `LivePlaces.IsPlacedByCode` guesses, as the link doesn't say whether code placed a copy |
| With `torch.prefab` open, the torches in the running crypt aren't tied to it | `LiveOrigins` only matches entities whose scene is the open one |
| "now 4" beside a field can't be kept | It's only a text |

## The idea

The editor sends the text of the files it has just written over the link, and the game follows them at once with the code it already has for saved files. One way in covers every edit: values, new and removed entities, moves in the tree, prefabs, undo and redo. The files stay the truth, and the slow way stays for edits by other programs and for new models.

I looked at sending each change as a `set` instead. That can't add or remove entities, and it would need a second copy of the engine's rules in the editor.

## Step 1: change only the fields that changed (`super`)

- In `SceneFollow.Change`, compare the old and new JSON of a component field by field and put only the changed ones into the component the entity has now. `LinkSetting.Put` does this already for `set`, so both share it.
- A field taken out of the file goes back to what the file's silence means. A list is replaced whole. A component the game took off is added whole.
- A copy that code placed counts its transform from where it was put, so its changed fields are worked out after that.
- Tests in `SceneFollowTests`: turn an enemy that has walked, change one field of a component whose other field the game changed, take a field out, a copy placed by code.

This fixes the jump for every way of editing, and is worth having alone.

## Step 2: files over the link (`super`)

A new request, with all the files of one command together, so a new prefab and the scene that places it arrive as one:

```
files {"scenes/crypt.scene":"{ \"entities\": … }","prefabs/props/torch.prefab":"…"}
```

- `SceneLibrary` reads these before the cooked ones, checks them with the usual rules and follows them between ticks, so it works while paused. No catalog, model or shader is read again.
- All or nothing: with a mistake in one, the game keeps what it had and answers `refused` with why.
- A sent file must not be undone by an older cook that lands after it. The cook keeps a scene's bytes as they are, so each sent file remembers the cooked text it replaced and the texts sent since. A cooked text that's one of the older ones is ignored, the newest one ends the override, and any other is an edit from elsewhere, which wins.
- Only scenes and prefabs are taken. Anything else is refused.
- A file that was deleted can't be sent, and goes the slow way.
- `spawn` gets a last word, `opened` or `placed`. Programs already have to skip words they don't know, so the link's version stays 1.
- Tests: while playing and while paused, two sends with the first one's cook landing in between, an edit from outside after a send, a prefab and its scene together, a mistake, a missing model.
- Update `docs/game-link.md`. The PR describes it for any tool and doesn't mention the editor.

## Step 3: send every edit (editor)

- A new `Live/LiveFiles.cs`. `EditorCommands.Refresh` has every change a command, an undo or a redo made, so it's told there, and it sends the new text of the scenes and prefabs among them.
- Edits that come quickly after each other are sent as the latest text only, with one request waiting at most.
- When the game refuses, such as for a model that isn't cooked yet, the cook still brings the edit as it does today, and a game that plays then says itself in the log when it can't take it from there either. A paused game takes in no cook, so there the refusal goes to the log at once. A game with an older link says it doesn't know `files`, and then nothing more is sent to it.
- A file that's gone goes the slow way. A renamed one is sent by its new name, with the scenes that the rename changed.
- `AwaitedMoves` goes away, so in a game with an older Super an enemy that's only turned jumps to where it starts once the cook lands. `LiveMoves` still sends its own `set`, as the file may already have the place something is dropped at. The file goes first, also when the game still has another to answer for, or it would put a dropped ball back up.
- `LivePlaces` uses `opened` and `placed` instead of `IsPlacedByCode`.
- Tests: `FakeLinkedGame` for what's sent and when. `RealGameTests` plays the real crypt in a window no one sees, edits, adds, moves, removes and undoes, paused and playing, and checks the entities the game tells of. It needs a graphics card, so it only runs with `SUPER_EDITOR_CRYPT` set to a built `Crypt.exe`, and CI skips it.

## Step 4: hold what's dragged (`super`, then editor)

A dragged thing's physics stands still until the drag is done, and it's let go with no speed and no spin. A ball dropped in the air then falls straight down from there. With Shift held as the mouse is let go, it's flung instead.

In `super`:

- Two new requests, `hold #12.0` and `release #12.0`. They put an internal `Held` component on the entity and take it off, which the link doesn't tell of and `capture` leaves out.
- While an entity is held, `BodySync` treats its dynamic body as one that only its `Transform` moves. It stays the same Jolt body and only changes its motion type, so its joints keep their anchors. Letting go sets its speed and spin.
- A held body jumps to each new place and doesn't sweep there, so a quick drag doesn't fling what's in its way. What it ends up inside of is still pushed out.
- A game that pushes a held body or sets its speed gets no error, and nothing happens. Pushing a body that isn't dynamic throws today, so this needs care.
- Both take effect in the next tick. Hold, move and release sent together also reset the speed, and it works in a paused game.
- What slept on a held body is woken when that moves away, so it doesn't stay in the air.
- `release` can also say what speed and spin to let go with, in the world's metres and radians per second: `release #12.0 {"velocity":[3,4,0],"spin":[0,2,0]}`. Without them both are zero. In a paused game it flies once that goes on.
- When the program on the link leaves, everything it held is released with no speed.
- Tests: a held ball stays in the air, falls from rest after a release, is pushed by the game while held, has a joint, is held and released while paused, the program leaves mid-drag, and a release with a speed, playing and paused.

In the editor:

- `LiveDrags` holds an entity when its drag begins and releases it after its last place is sent, also when the drag is given up. It then goes back to where it was, with no speed, as the speed it had isn't kept.
- A place that's typed, dropped to the floor or undone sends all three at once.
- A game with an older link refuses `hold`, and the drag works as it does today.

Flinging, in the editor's live view:

- Shift is looked at when the mouse is let go. It's free there: it only means adding to the selection when the button goes down. Without it a drag never flings, so placing something with a quick move stays safe.
- The speed is what the handle did over the last 0.1 s, before snapping, turned from the parent's space into the world's. A mouse that rested before it was let go gives none. An arrow flings along its axis, and the rotate handle gives spin. It's at most 50 m/s, as a small move is a long way when the camera is far off.
- A fling is only for the running game. Nothing is written to the scene's file, so the ball starts where it did at the next Play, and there's nothing to undo.
- The drag ends there: `LiveDrags` sends the release with the speed and must not put the entity back, and the live view shows where the game has it from then on.
- While Shift is held during a drag of a dynamic body, a line shows which way and how fast it would go.
- Something that isn't a dynamic body can't be flung, and Shift does nothing there.
- A ball that's dropped and saved has fallen on by the time the game takes in the file, which puts it back up. `AwaitedMoves` then gives it back where it was, which can show for a frame or two. Steps 1 to 3 together make that unneeded. It only does so while the game shows in the scene view.
- Tests: with and without Shift, a mouse that rested, a turned parent, snapping on, the file unchanged after a fling, and one with a real game where the ball lands away from where it was let go.

Only dynamic bodies are held. What the game's own code moves, such as a walking enemy or a tween, goes on moving during a drag, and so do ragdolls and characters.

## Step 5: drags of any value (editor)

- `ComponentSubject.Try` passes on every component's value, not only the transform's, and `LiveFieldDrags` sends it with `set`, at most three waiting as `LiveDrags` does. Several selected entities, a point on a shape and a slider do the same.
- A slider still becomes a command once it rests, so one drag is one undo.
- Giving up a drag puts back what the game had. Letting go writes the file, which goes over by step 3. When the game hadn't taken the last step, it gets that too.
- A field the game has no value for, or whose component it took off, isn't dragged there, as nothing could be put back. It waits for the end of the drag.
- The light's ball in the scene view follows its range while that's slid.
- "now 4" goes under a number with a slider, not beside it. It goes away during a drag, which made the slider wider under the mouse.

## Step 6: keep what the game has (editor)

- A click on "now 4" writes that value to the scene, as one command that can be undone. It isn't offered where the value is refused by the field or can't be written in a file.
- A place is only offered when the entity is where the file has it, as `LivePlaces` tells. Numbers lose the digits that are only there because the game counts in floats.
- "Keep from game" in the menu of an entity does it for all its fields that differ, after showing which. What was shown is what's kept, though the game goes on. It's one command, `scene change`, which sets several values of an entity.
- An entity the game made gets "Add to scene", for one that `scene capture` could write. It lands under the same parent when that's in the scene, and can't be added when it's under another of the game's own.
- It's one command, `scene bring`, which asks the game for that entity alone with `capture #12.0`. What it has that names an entity outside it is left out and said in the log.
- The game goes on with the one it made, and gets a second from the file. Code that makes it does so again on the next Play, so that code has to go once the scene has it.

## Step 7: tie more of the game to what's open (editor)

- With a prefab open, `LiveOrigins` also matches its copies inside the scene the game runs, through the scenes' own `prefab` keys. Moving the prefab's parts then shows in every copy during the drag. A copy that writes a value of its own keeps that, as it does in the file.
- That goes from the prefab to its copies only. A copy that's moved in the game isn't saved in the prefab, as the scene it's in is the one to have that.
- An entity from a scene that isn't open gets a button in the properties that opens that scene with it selected.
- Several of the game's entities can be selected and moved at once, as in the scene. Those that the file has are saved with one command, and an undo puts the others back too. With one of the game's own among them nothing is selected in the scene, so that no key or menu changes only a part of them. The fields are then of the one that was picked last.

## Order and size

Each step is a pull request of its own, but for step 4. 1 and 2 go to `Artmann/super`, and 3 needs both. 4, 5, 6 and 7 don't need each other, and 4 doesn't need 1 to 3 either, so it can come first. It's two pull requests, one in each repo. Steps 1 to 3 are the ones that matter most: after them the game is right after every edit.

## How to tell it works

- From a command to the entity's new value coming back over the link: under 50 ms in the crypt, playing and paused. Measured in `RealGameTests`: 14 to 45 ms, and about 0.1 s for the first edit on a busy machine.
- A scene of 5,000 entities: measure what one edit costs the game's frame. All of the scene is read again, so if that's more than a frame, reading moves to another thread and only following stays on the game's. Measured in step 2: 1,000 entities take about 6 ms, and 5,000 take 25 to 170 ms, and more for the first few edits. Nothing was moved to another thread yet.
- The existing speed tests (`LinkSpeedTests` in `super`, `LiveSceneSpeedTests` here) stay within their budgets.

## Not in this plan

- Sending records and other JSON the same way. They'd use the same request later.
- Taking edits into the game that waits for Play, in place of starting it again. It could save the three seconds after each edit, but the game's code may have read the scene already.
- Picking an entity by clicking in the Game tab.
