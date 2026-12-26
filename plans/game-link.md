# Game link

Part of the [Super Editor plan](editor.md). The link between a running game and the editor. [live-game.md](live-game.md) and [scenes.md](scenes.md) depend on it.

The first two steps under [Order](#order) are built. The engine's side is on the branch `feat/game-link` in `super` and isn't merged: `--link <path>`, described in its `docs/game-link.md`. The editor's side is in `src/SuperEditor/Live/`. It speaks lines over a socket and needs nothing new from Super to build, so it works with the released Super too, but a game has a link only when it's built with a Super that has one.

## What's built

- The game listens on a socket that is a file, so nothing is open on the network. `GamePlay` picks the path, starts the game with it and takes the file away afterwards.
- The Game tab, beside Hierarchy and Records, shows the running game's entities as a tree. The components of the selected one are in the properties, as they are now, and can't be changed. The editor asks for the entities only while the tab shows.
- Pause and Step are in the title bar, after Play and Stop.
- In the engine's test, 5,000 entities that all move add about 0.2 ms to a tick with a program on the link. The game copies its components and another thread does the rest.

## Decided while building

- The log panel still reads what the game prints from its output, though the link carries it too. The output also has what comes before the link is up and what a crash leaves, and both would show every line twice. The link's log is for tools that didn't start the game.
- The link needs the `content.dev.json` that a build writes beside a game and never publishes. A published game has the link's code, but nothing can turn it on. A game with no content has no such file, so it has no link either, and the editor starts it without one.
- A game that was paused goes on when the editor lets go.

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

- First the log and a read-only list of entities, which is all [live-game.md](live-game.md) needs. Done.
- Then pause and step. Done.
- Then setting values and writing out a scene, when the scene work reaches them.
