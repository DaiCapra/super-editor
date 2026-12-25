# Game link

Part of the [Super Editor plan](editor.md). The link between a running game and the editor. [live-game.md](live-game.md) and [scenes.md](scenes.md) depend on it, and Super doesn't have it yet.

This isn't started, in the editor or in the engine. What the game prints already reaches the log panel, but that is read from its output and not over a link.

## What it carries

- From the game: its log, which entities exist, their components and values, and where they are. After the first full list it sends only what changed.
- To the game: pause, step one tick, carry on, set a value on an entity, and write the world's entities out as a scene.
- Every message is one line of text, in the style of the editor's commands, so a session can be read, saved and replayed.

## Rules

- It works on the same machine only. Nothing listens on the network.
- It is off unless the game is started with a flag for it, and it is not in a shipped game at all.
- A game with nothing listening does no extra work, so the link costs nothing in normal play.
- It has to stay cheap with thousands of entities. A test measures a tick with the link on and with it off.
- The game never waits on the editor. If the editor is slow or gone, the game drops messages and keeps running.
- Messages carry a version. A newer editor reads an older game's messages, and each side skips what it doesn't know, as [upgrades.md](upgrades.md) asks of files.

## Engine work, in `super`

- The link itself, and the flag that turns it on.
- Sending the world's entities and their changes, using the component schemas that [scenes.md](scenes.md) needs anyway.
- Pause and step asked for from outside the game.
- These PRs present it as a debugging tool for any game: tests, scripts and agents can look inside a running game and pause it. They don't mention the editor.

## Order

- First the log and a read-only list of entities, which is all [live-game.md](live-game.md) needs.
- Then pause and step.
- Then setting values and writing out a scene, when the scene work reaches them.
