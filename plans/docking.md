# Panels that dock and float

Part of the [Super Editor plan](editor.md). Every part of the window between the title bar and the status bar is a panel of its own: Hierarchy, Scene, Game, Records, Files, Properties, Log and Problems. A panel can be dragged beside, over, under or among the others, or left to float over them.

This is done, inside the editor's window. Panels in windows of their own are the next step, below.

## How it works

- A tab drags its panel. The line behind the tabs drags the panel that shows, or the whole window when it floats.
- While a panel is dragged, guides show at the four sides of the window and round the middle of the group under the mouse. Letting go on one docks the panel there, and what it would get is lit up. Letting go on other tabs joins them, and anywhere else the panel floats. Escape leaves it where it was.
- The lines between panels drag, and so do the right and bottom edges and the corner of a window that floats. Escape puts them back.
- A right click on a tab has Float or Dock, and Close. The Panels menu at the right of the title bar has every panel, and Reset layout.
- The layout is kept between runs in the person's own folder, as the open log was before. A panel that's put away comes back where it was.
- The piece with the scene view takes the room that's left when the window changes size. The others keep theirs.

## What follows what

Before this, one tab decided the left, the middle and the right of the window at once. Now they are apart, so two things follow what was done last:

- The properties are of what was selected last: an entity, a record or a file.
- The keys are the panel's that was worked in last. The hierarchy and the scene view share theirs.

## Limits

- The scene view docks but doesn't float. It reads the mouse from under the interface, so a click on it would also reach the panel it floats over.
- The game's own window lies over everything the editor draws. While a panel floats over the Game panel, the game is hidden, and the panel says so.

## The code

`src/SuperEditor/Docking`. `DockLayout` is the tree of rows, columns and groups that's kept, `DockPlaces` works out where everything is for one size of the window, `DockSpots` says where a dragged panel would go, `DockDrag` follows the mouse, and `DockView` draws it. `EditorPanels` is what the rest of the editor asks and tells.

## Later: windows of their own

Dragging a panel out of the editor's window, such as to a second screen. `DockFloat` already keeps a group with a place and a size, so the layout has room for it. Super draws to one window today, so this needs engine work first: a second window with its own swapchain, input and interface.
