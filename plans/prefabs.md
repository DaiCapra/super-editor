# Prefabs

Part of the [Super Editor plan](editor.md), beside [scenes.md](scenes.md).

A prefab is a thing to place, such as a torch. It has its own name, file type, folder and icon, so it's never mistaken for a scene that can be played. Inside, it's what a placed scene is: nesting, changes in one place, taking out, applying and following a saved file are the same code.

Steps 1 to 7 are built. The engine's side has to be in `super`'s `main` before a game can load a project with prefabs.

## Scene or prefab

- **Scene:** `content/scenes/crypt.scene`. A place the game goes to, with `scenes.Go("crypt")`.
- **Prefab:** `content/prefabs/props/torch.prefab`. A thing to place, with exactly one entity at its top. `Go` refuses it, and code places it with `scene.SpawnPrefab("props/torch", ...)`.
- An entity places one with `"prefab": "props/torch"`. `"scene": "rooms/hall"` stays, for splitting a big level into smaller scenes.
- A prefab can place prefabs, not scenes.
- In commands and in the editor's own code a prefab's name ends in `.prefab`, such as `props/torch.prefab`, as a scene can have the same name. What the editor shows leaves it out where an icon or a word says it's a prefab.

## Why

Unity keeps scenes and prefabs apart, and that's what this takes, with its overrides, variants and unpacking. Godot calls both scenes, so a torch and a level look alike. Its one file format for both is the part worth keeping. Unreal has two systems that overlap, Blueprints and Level Instances.

## What there is

- **Making one:** "New" in the files, "Make prefab" on an entity in the hierarchy, or `prefab new`. "Turn into prefab" on a scene file, or `prefab convert`, makes a scene one and changes what places it. A scene with several entities at its top gets one over them.
- **Placing one:** drag it from the files into the scene view, where it stands on what's under the mouse, or onto a row of the hierarchy. There's also "Place" in the menus and `scene place`.
- **Working inside a copy:** what's in a copy can be selected in the hierarchy, and in the scene view with a second click. Moving or changing it writes that for this copy only, in the scene that has the copy.
- **Settling changes:** a changed row has a dot. The properties of a copy list what's changed, each to apply to the prefab or to revert, and both for all at once as one undo step. Where a copy stands is never applied, as that would move every other one.
- **Unpacking:** "Unpack", or `scene unpack`, writes one level of a copy out as plain entities. It's refused if anything laid out would change by it.
- **Variants:** `prefab variant`, or "New variant" in the files, makes a prefab that places another and changes values.
- **Finding:** prefabs have thumbnails, "Used in" on a file lists the scenes and prefabs that place it, and a copy has "Select all copies" and "Replace".

## Decisions

- Scenes can still place other scenes.
- Dragging something inside a copy writes a change there, as in Unity.

## Not yet

- Editing a prefab with the scene around it dimmed.
