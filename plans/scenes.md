# Scenes

Part of the [Super Editor plan](editor.md). A scene system modelled on Godot's, which is the best of the three big editors.

The editor's side is built, but for what the sections below list as open. A game can load, place and follow scene files, with Super's `main`. The editor reads the format below by the engine's rules, with a reader of its own.

## What's next

The editor's side is built, but for the small things listed as open in "The scene view" and "Editor work" below. Two things wait for the engine:

- The shape hints, which the editor reads already.
- A game that follows a saved file takes a changed transform whole. Setting only the fields the file changed would let something be turned that has walked, with no jump back to its start.

## Where Super is today

- A scene is a C# method that spawns entities, or a scene file, and a prefab is one or the other too (`docs/ecs.md`, "Scenes" and "Scenes in files").
- The editor can't edit a method, so it opens the files only.

## What to take from Godot

- One format for everything. A scene is a tree of things, and so is a prefab. They're kept apart by name, as [prefabs.md](prefabs.md) says, so a torch isn't mistaken for a level.
- A scene can be placed inside another scene, to any depth: a torch in a room, the room in a level.
- A placed scene stores only what differs from its source. Change the torch, and every torch in every room changes, except the values a room set for itself.
- Any scene can be run on its own, so a torch or one room can be tested without the whole game.
- Scenes are text files that read and merge well.

## What to do differently

- Godot's files hold numbered ids that change on save and make noisy diffs. Ours hold none, as the plan's decisions already say. An entity is known by its name, which is unique among its siblings, and by its path, such as `door/handle`.
- Godot attaches a script to each node. Super is an ECS, so an entity holds components, which are plain data, and the game's systems do the work.
- A rename fixes every path that points at the entity, the same rule as for files. As with files, it lists the lines of C# code that still have the old name, such as `scenes.Go("crypt")`.

## The building block: Super's entity

Unity has game objects, Godot has nodes and Unreal has actors. Super keeps its own entity, an ID with data components on it, and takes only the scene structure from Godot.

- Unity's game object is the closest in shape: a thing with a bag of components. Its components carry code, though, and Super's carry only data, which is easier to save, compare and undo.
- A Godot node has one type, so features are combined by adding child nodes. In Super a feature is another component on the same entity, so trees are shallower.
- An Unreal actor is built by class inheritance with code inside the object, the opposite of an ECS. Nothing is taken from it now.
- The entity that is edited is the entity that runs. There is no second model converted into entities, as Unity's own ECS has with baking.
- One file per entity, as Unreal 5 does for big levels, is left for later. Placing scenes inside scenes gives most of it.

## The format

One scene per file in `content/scenes`, with a name that ends in `.scene` so Windows opens it with the editor, in the same JSON as the catalogs, with comments and trailing commas. Not Hjson: the schemas, VS Code and .NET all work with JSON as it is, and a project keeps one format.

```json
// content/scenes/crypt.scene
{
  "entities": {
    "door": {
      "model": "models/door.glb",
      "children": {
        "handle": { "model": "models/handle.glb" },
      },
    },
    "floor": {
      "transform": { "position": [0, 0, 0] },
      "model": "models/floor.glb",
      "static": {},
    },
    "torch-left": {
      "prefab": "props/torch",
      "transform": { "position": [-2, 1, 0] },
    },
  },
}
```

- Entities are an object keyed by name, not a list, and so are children. Two entities side by side can't share a name, and two people who each add one don't conflict in git.
- The order in the file means nothing. The editor puts a new entity at its place by name, with a trailing comma on every line, so adding one changes only its own lines. It never reorders the entities already in a file.
- An entity has components and children.
- `"prefab"` places a prefab there, and `"scene"` another scene. A key beside it overrides values of that component on the placed scene's root. Only the values written are overridden: the example moves the torch and leaves its rotation and scale to the torch's file, so a later change to those still arrives. Overrides deeper inside are written by path.
- A component points at another entity by its path in the scene, such as `"opens": "hall/door"` on a switch. A rename fixes the path, and `check` reports one that leads nowhere.
- `scene`, `prefab` and `children` are the format's own words, so a component can't have one of those names. `check` reports a clash.
- The editor names a new entity after what it is, with the next free number, such as `tree-201`. Names stay short and readable, with no random part. Two people who each add a tree at the same time get the same name, which shows as a small conflict in git that one of them fixes by renaming.
- A path set to `null` takes something out of the placed scene, there only: `"flame": null` takes out that entity with everything under it, and `"flame/pointLight": null` only the component. When both could be meant, it's the entity. Taking out what isn't there is a mistake.
- A scene can't inherit from another scene. A variant places the original and changes values.
- Component types come from schemas, the same way record types do, so the editor still doesn't load the game's assembly.
- A big level is split by placing smaller scenes in it, which also keeps two people out of the same file.

## The scene view

The scene view is the editor's 3D view of a scene, with its own free camera, as in Unity.

This is done, but for what's open below. The camera moves as in Unity. The right button looks round on the spot and flies with W, A, S, D, Q and E, and the wheel sets the fly speed meanwhile. The middle button slides, and a click with it puts what's there in the middle. Alt with the left button orbits, with the right one zooms, with Ctrl and the left one slides, and with the wheel zooms to the cursor. F frames what is selected, and so does a double click in the hierarchy. Unity's arrow keys and Shift+F aren't there: the arrows move through the hierarchy. A click selects, and with Shift or Ctrl it adds to what is selected or takes out of it. A drag over the view draws a box and selects what shows anywhere in it. In the hierarchy Shift selects every row from the last one clicked, Shift with the arrows does the same, and Ctrl+A selects all rows. Delete, Ctrl+D, Ctrl+G and a drag in the hierarchy are of everything selected, and Delete is one command. The entity that was picked last has a handle, and W, E and R, or the toolbar, pick whether it moves, turns or scales. A drag of it changes everything selected as one command: several are moved the same way in the world, turned round the one with the handle, and scaled each where it stands. Turning has a ring for each number in the file. End, or the toolbar, puts what's selected down on what's under it, or on the ground. It moves in steps from where it was while "Snap while moving" is on in the toolbar, or with Ctrl held, which does the other of what the toolbar says, and Ctrl+G, or "Snap to grid" in the hierarchy's menu, puts the selected entity at the nearest whole number of steps on every axis. The step is a setting, 0.25 to begin with, and there's one for angles, 15 degrees, and one for scales, 0.1. There is a ground grid. The title bar has the open scene's name, and every open scene has a tab over the view, as in Godot. A scene keeps what's selected and folded in it and where its camera is while another shows. Ctrl+Page Down and Ctrl+Page Up go through the tabs, and Ctrl+W closes one, also the last. A double click on a scene file in Windows Explorer opens it, unless the setting "Open scenes from Explorer" is off or another program has such files. A toolbar over the view's corner has the tools: frame the selection, the side to look from, the three handles, the four ways to draw the scene (wireframe, shaded wireframe, unlit and shaded), the grid, snap to grid, snap while moving, and the snap step. End drops what's selected to the floor. The picture's quality is in the settings, on the Scene view page. A quality (Fast, Balanced or Best) sets in one go what a frame costs: the resolution the scene is drawn at, the sun's and the contact shadows, ambient occlusion and anti-aliasing, each of which is a setting of its own too. The wireframe and unlit are Super's own views of the whole frame, `DebugView.Wireframe` and `DebugView.Unlit`, over the sky blue those have. Super has no wireframe over the lit scene, so the shaded wireframe draws the box round each thing. A tool is an entry in `SceneTools`, and the toolbar shows whatever is listed there. One of Super's shapes, such as `"model": "sphere"`, shows as it is, and so does a model of the game's own, with the colour, the opacity and the picked meshes its component has. One with a place and no model shows as an icon when `ComponentIcons` has one for a component of it, such as a light, a sound or a spawn point, and else as three axes.

The menu on the toolbar, or 7, 1, 3 and 5 on the number pad, looks from the top, the front, the right or with perspective again, and Ctrl with one of the first three from the other side. Those pictures have no perspective, and turning the camera leaves them. The selected entities show the shapes of their components: a light's range or cone, a collider, a zone, a camera's view, and a game's own field that has a shape hint. A camera that isn't selected has a small pyramid that opens the way it looks. Ctrl+Shift+F, or "Align camera with view" in the menu on the toolbar, gives the selected camera the view there is, as in Unity, with the command `scene aim`. It keeps the angle it covers. A point on a shape can be dragged to change the number, also with one command. `select`, `camera frame`, `camera view` and `camera place` are commands for an open editor, and `--view`, `--camera` and `--handle` start it that way, such as for a screenshot.

The game's models come from its last build, as Super draws what was cooked and not the source file. They're read beside the interface, and a build that changes them is noticed within a second or two. A box stands in for a model that isn't read yet, isn't in the build or is broken, so a game that was never built shows boxes. Clicks, outlines and framing go by the box round the model. The model's own surface shader, its texture override, fades and levels of detail, and an animation's pose don't show. The box round a model with only some of its meshes picked is still the whole model's. A view that gets another size, such as when the log opens, reads all the models again, which can hold a big scene's window up for a moment.

Still open:

- A double click in Explorer starts another editor, also when one has the project open already. It should open a tab there.
- The open tabs aren't remembered between runs.

- It is the editor's viewport from the plan's decisions: an inner game the editor draws itself, holding the scene's entities.
- Camera: fly, orbit around the selection, zoom, and a key to frame what is selected. Top, front and side views.
- Click to select, drag a box to select several, and the scene tree and the form follow the selection. Selecting in the tree frames nothing by itself, so the view never jumps.
- Move, rotate and scale handles, with snapping to a grid and to an angle, and "drop to the floor".
- A ground grid, and the icons and shapes for things with no model.
- Every one of these is a command, so an agent can aim the camera, select and take a screenshot.

### While the game plays

This is built, over the [game link](game-link.md). The scene view is of the running game as soon as one plays, and of the scene again after a click on its badge, after another scene is opened and once the game ends: its entities with their models, icons and shapes, picked and moved as in the scene, one at a time. The badge says "Live" then, and a note under the toolbar says whether a move is saved.

- A move, turn or scale of something from the open scene is written to its file, and the game gets it at once, also while it's paused. A number typed in the properties is the file's own, which the game takes in as any change of a file.
- Ctrl+Z takes such a move back in the game too, as long as nothing else was changed after it. It puts the entity where the file has it, not where it had walked.
- What the game's code made, what's from another scene, and what the game or its code has put somewhere else than the file says, is changed in the game alone.
- A shape's points can't be dragged there. An entity picked in the hierarchy is selected in the game too. `select` and `camera frame` mean the scene's file, so they leave the running game; `camera view` and `camera place` don't.
- A place in the file counts from the parent. What's dropped on a cart that has driven off starts on the cart, where that starts.

A file edit takes about 0.6 s to reach a real game. Because of how the engine follows a file, something that was only turned stands at its start for a moment before the editor puts it back where it had walked to. An undo from outside this view, or a second quick edit before the game has read the first, can lose where it had walked to.

What it was to be:

- The scene view shows the running game, live, from its own free camera. The Game tab shows what the player sees, and the scene view lets you fly around the same moment and look from anywhere.
- The game sends its entities to the editor over the link in [game-link.md](game-link.md): which ones exist, their components and where they are. The editor mirrors them into the scene view, so selecting, the tree and the form all work on the live game.
- The form shows the live values, changing as the game runs. Entities the game spawned in code show too, marked as not part of the scene file.
- The game stays its own process. No game code runs in the editor, and a crash in the game leaves the editor and the scene view standing.
- The picture is drawn by the editor's Super, so it is close but not exact, and what the game draws by hand in `Draw` doesn't show. The Game tab, beside the scene view, is the true view.
- Pause and step one tick from the editor, so a moment can be looked at from every side.
- A badge says "Live" or "Scene", so it is always clear whether the view shows the running game or the file.
- Editing in the live view follows the rule under "Editor work": a value that belongs to the scene file is written to the file and kept. This holds for an entity the game has moved too: drag an enemy that has walked, and where it is dropped becomes its start position in the file. The form says so before the drop, since it is easy to save a position by accident, and one undo takes it back.
- A change to something that exists only in the running game, such as an entity spawned in code, changes the game alone and is marked as not saved.

## Engine work, in `super`

The first three are merged in `super`'s `main`: the format, its loader and schema, `scenes.Go("crypt")`, `scene.Spawn("props/torch", ...)` and scenes in `--check-content`. A game's own components are structs marked `[SceneComponent]`, and a component's key is its name in camelCase. The open scene also follows its file when that's saved: only the entities and components the file changed are changed in the game, and `scene.Find("door/handle")` finds an entity by its path. What the live view needs of the engine is merged too, over the [game link](game-link.md): the entities as they change, pause and step, setting values, and writing the world out as a scene file. Not started: picking and gizmos, and the shape hints. Since super #572 a file can hold nearly all of Super's components, such as emitters, decals, tweens, flicker, camera rigs by their kind, and an `animated` that plays one clip round and round. States and actions for an animator are still built in code, and so are meshes made in code. The engine's `docs/ecs.md` lists what a file can't hold yet.

- The scene format, its loader and its schema. Loading is `scenes.Go("crypt")` beside today's `scenes.Go(scene => ...)`.
- Placing a scene from code, such as `scene.Spawn("props/torch", Transform.At(...))`, so code and data scenes mix. Scenes written in code stay: code for what is generated, such as a random dungeon, and files for what is placed by hand.
- Schemas for the engine's own components and for the game's.
- A running game reloads a scene when its file changes, as catalogs do today.
- Picking and 3D gizmos, which the plan already lists as missing.
- When a scene file changes under a running game, only the changed entities and values are updated. The rest of the game's state, such as where an enemy has walked, is left alone. How far this can go needs its own design.
- Schema hints that say how to draw a field in the viewport, such as `"x-super": { "shape": "radius" }` or `"x-super": { "shape": "box" }`, in the same way as the hints in [record-form.md](record-form.md).
- The running game sends its entities, their components and their positions to the editor as they change, for the live scene view. It has to stay cheap with thousands of entities, so it sends only what changed, and nothing when no editor is listening.
- Pause and step one tick, asked for from outside the game.
- A way to write a running world's entities out as a scene file, over the link in [game-link.md](game-link.md).
- These PRs present data scenes as a game feature, which they are, and the rest as debugging tools any game can use. They don't mention the editor.

## Editor work

This is done, but for what's open below. The scene commands below are there, with `scene unset` and `scene describe`, and the hierarchy is edited by hand through them. The editor reads a file by the engine's rules: a placed scene with one entity at its top is the entity that places it, and changes deeper inside, such as `flame/pointLight`, are read and set with `scene set`. With a game that reads scenes, `check` shows what the game's `--check-content` says of them, each problem once. The editor's own reader speaks only for what the game says nothing of, and for a folder of scenes with no game. The properties have a form for each component, from the schema that the game writes, `content/.schemas/scenes.schema.json`, with the same fields as a record's. What an entity has from the scene it places shows as the defaults, and only what's changed is written. "Add component" lists the components the entity doesn't have and starts one with the least it has to have, and the cross beside a component's name removes it. A component that the schema doesn't know shows as the file has it. Without a schema only the transform has fields, and the form says that the game has to be run once.

Still open:

- "Apply to source" has a button for a whole component and not for one value of it. `scene apply` does both.
- Vectors that differ between several selected entities can't be edited together, but for the transform's.
- What a game asks for with `world.Require` isn't known to the editor, so it doesn't show as added automatically.

With several entities selected, the properties are of what they have in common, and an edit is one command for all of them. A component that Super adds by itself, such as the transform a model needs, shows as added automatically and is written once it's changed; `AddedComponents` lists them, as the schema doesn't say. What a check finds wrong shows at the field it's in. "Make prefab" in the hierarchy's menu is `scene extract`: the place and the turn stay with the entity that places the new scene, the scale goes into it, and a component that names an entity outside it stays too. A running game takes in what's saved, within a second. `scene arrange` moves, turns and scales several entities at once.

The cross beside a value or a component that's written over a placed scene's takes the source's back, and the arrow beside a component applies it to the source with `scene apply`. The hierarchy lists what's inside a placed scene under the entity that places it, closed at first. Each row can be selected, and what's changed on one is changed in that copy only. A right click takes the entity on such a row out of this placing, with `scene take-out`, and its row stays, marked as taken out, to put it back with. The properties of the placing entity have the same for components too, under "Take out", and list what's taken out with a cross that puts it back. "Change inside" there picks a component of an entity inside, such as `flame/pointLight`, and gives it a form with the placed scene's values as the defaults. Taking an entity out also takes out what was changed in it there, as one undo step. Putting back is `scene unset`, and doesn't bring those changes back. A component that an entity inside doesn't have yet can only be added with `scene set`. Renaming or moving an entity inside a placed scene also changes the scenes that place it, and those that place them: the keys that change it there, such as `flame/pointLight`, and the values that name it. `scene rename` and `scene move` list the lines of C# code that still have the old path. A scene itself is renamed as any file is, with `rename`. `scene capture` is there.

- A scene tree panel, the viewport with picking and gizmos, and the form from [record-form.md](record-form.md) for the selected entity's components.
- The main action on an entity is "add component", not "add child". A child is only for something with its own position.
- An entity with no `Transform`, such as a score or a level's progress, shows in the scene tree but not in the viewport.
- Components that Super adds by itself, such as the `Transform` a `Model` requires, show in the form as added automatically. They are saved only once they are changed.
- The tree is the `Parent` component: `children` is how the file writes it, and dragging an entity in the tree gives it a new parent.
- Commands that name their target by scene and path: `scene add crypt door/handle`, `scene set crypt door/handle transform.position [1,0,2]`, `scene place crypt props/torch.prefab torch-right`, `scene copy crypt door side-door`, `scene move`, `scene rename`, `scene remove`.
  - A new entity goes among its siblings by name, and nothing that is there is reordered. The comments written for an entity go where it goes.
  - Renaming or moving an entity also changes the components of its scene that name it by its path, and the answer lists them. Until the schemas say which values are such paths, a text that is exactly the path counts as one.
  - Moving an entity under another keeps the numbers of its transform, which then count from the new parent.
  - Removing an entity leaves what still names it, and the answer lists that.
  - A copy is given its path, so the command does the same every time. What in the copy names the first entity, or something under it, names the same thing in the copy.
- The hierarchy is edited by hand through those commands. F2 renames in the row, Delete removes, Ctrl+D duplicates to the next free name (`pillar-5` after `pillar-4`), and a drag onto a row or onto the empty part under the rows moves. A right click has the same as a menu, and one on the empty part adds an entity or places a scene.
  - The answer of a rename or a move, and of its undo and redo, says which path became which, and the journal keeps it. So the entity stays selected, and folded as it was, whoever ran the command in this editor.
- "Make prefab": turn a selected part of a tree into its own prefab and place it back where it was.
- Moving something in the viewport is a drag, so it is a preview and then one command, as [commands.md](commands.md) says. A running game shows the preview too, over its link, and puts the entity back when the drag is given up.
- Edits made while the game runs are kept. An edit writes the scene file at once and the game takes it in, so a level can be tuned while it is played. Nothing is thrown away when the game stops, as it is in Unity.
- The form shows where each value of a placed scene comes from: the source scene, or an override set here. "Reset" takes the source's value back, and "apply to source" moves the override into the source scene, so every place it is used gets it. Both are commands.
- `check` covers scenes: a placed scene that doesn't exist, a scene that places itself, directly or through others, and an override for an entity that was renamed or removed. A stale override is reported and kept in the file, never dropped silently.
- Things with no model, such as a spawn point or a trigger zone, draw as an icon, and their hinted fields draw as a sphere or a box that can be dragged to change the value.
- `scene capture <name>` saves the running game's entities as a new scene file, for keeping the exact state where something went wrong, or for building a level by playing it.
- `scene describe <scene>` prints the tree with its components as text, and `--screenshot` takes a camera's name. With the scene commands, an agent can build a level and check its own work.

## Where it goes

- The first part of the editor's side was built early, on the editor's own reader. The scene format in the engine, the live game and the game link are done since. The content browser is done too, so the rest comes next, before packages and agents.
