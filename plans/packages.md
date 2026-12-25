# Packages

Part of the [Super Editor plan](editor.md).

A Super game is a plain .NET project, so a package is a NuGet `PackageReference` in the game's project file. The editor adds no package format or registry of its own.

This isn't started. Building against Super's source works already, but it is set up by hand and not with `package link`. The editor and the sample's game both read a `Super.local.props` that git ignores, which says where the source is. `engineFolder` in a project's `launcher.json` links nothing: it tells the editor which source to watch, so that a change to the engine has the game built again.

- Commands: `package search <text>`, `package add <name> [version]`, `package remove <name>`, `package update <name> [version]`, `package list`, which also shows what has a newer version.
- They run the `dotnet` CLI, which the game needs anyway. It already handles restore, private feeds in `nuget.config` and central versions in `Directory.Packages.props`.
- `package add` with no version takes the newest stable one, then records that exact version in the journal. Replaying or sending the command gives the same bytes, as the rules in [commands.md](commands.md) ask.
- Undo puts the project file's bytes back and restores again.
- A Packages panel on top of the commands: a search box, the installed list with versions, and one click to add, update or remove.
- After a change the editor restores and rebuilds. It doesn't start or restart the game. A failed restore or build shows in the log panel and as a `--describe` error, with undo one step away.
- Package code runs in the game, never in the editor, so a bad package can't break or take over the editor.
- Super is a package too, so updating the engine is `package update Super`. It has to be the easiest update of all:
  - When a project opens, the editor checks in the background for a newer Super. It never waits on the network, and stays quiet when offline.
  - A notice in the editor says "Super 4.5.0 is available" with an Update button. `--describe` reports the same line for agents.
  - The button shows the changelog between the two versions, then runs `package update Super`: it changes the version, restores and rebuilds.
  - If the new version changed a file format, it says so and offers the `migrate` dry run from [upgrades.md](upgrades.md). It never migrates on its own.
  - If the build fails, the errors show in the log and one undo puts the old version back.
  - If the new Super is newer than this editor knows, it says which fields may be degraded before the update, not after.
- `package link <name> <folder>` makes the game use a copy of the package's source on disk instead of the downloaded one, such as `package link Super C:\Data\Super\super`. A fix made in that folder shows in the game at the next build, with no new version to publish. `package unlink <name>` goes back to the downloaded version.
- A link is written to a local file that git ignores, never to the project file, because it holds a path from one machine. The project file gets one line, once, that reads the local file when it exists. So a link can't be committed, and everyone else keeps building against the downloaded package.
- `package list` and the Packages panel mark a linked package clearly, so a game isn't shipped from a linked build by mistake.
- A package can bring record types of its own. `schemas refresh` in [shell.md](shell.md) writes schemas for them too, so an inventory package's item types show in the editor and are edited like the project's own.
