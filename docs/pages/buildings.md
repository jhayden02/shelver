# Buildings

Setup for buildings, their floors, walls, doors, and shelves. Administrators only. Designed for
a desktop.

## List

**Status: built.**

- Lists every building with its number of floors and a link to edit it.
- With no buildings, the page shows only a centered "Create building" button in the space a
  floor would fill.

## Create

**Status: built.**

- **Name:** required, at most 100 characters.
- **Number of floors:** 1–20, fixed after creation.
- **Floor 1 width and height** in decimal feet, 3–3,000 ft. Other floors start with the same
  size.

A new building opens in the editor on floor 1 and appears on [Home](home.md) at once.
Everything here except the number of floors can be changed later.

## Floors

**Status: built.**

- Numbered 1, 2, 3 upward.
- Each has its own width and height, 3–3,000 ft.
- The number of floors never changes. A building created with the wrong count is deleted and
  created again.

## Editor

**Status: built,** except locks.

Edits one floor at a time, scaled to fit the screen, with floor links when there is more than
one floor. Its controls are in two boxes:

1. **Size:** the floor's width and height, saved only by "Save floor" in its own box at the
   bottom, so a mistake can be dropped by leaving the page.
2. **Structures:** "Add wall", "Add door", "Add shelf", a Single/Double switch, and Delete.
   Each is greyed out unless it applies to what is selected. Every change except a shelf's
   fields is saved as it is made.
   - Walls are horizontal or vertical segments. "Add wall" drops one across the middle of the
     floor and selects it. Dragging a wall moves it, and dragging a selected wall's end
     resizes it. Positions snap to a 6-inch grid, or to the floor's edges and other walls'
     ends.
   - Doors are single or double. Each sits on a wall and is deleted with it. "Add door"
     places a single door at the middle of the selected wall. Dragging a door slides it along
     its wall. The switch sets the selected door's kind. A door is drawn as a light gray
     stretch of its wall.
   - "Add shelf" opens a panel for the name, width, depth, and levels, with Add and Cancel.
     Add places the shelf in the middle of the floor. Selecting a shelf opens the same panel
     filled in, with Save, Rotate, and Cancel. Nothing in the panel is saved until Add or
     Save. Dragging a shelf moves it, snapping to the grid, wall faces, and other shelves'
     edges.
   - Delete, or the Delete key, deletes what is selected.

Dragging and resizing use one hand-written script. See
[architecture.md](../architecture.md#stack).

### Rules

- Every wall, door, and shelf lies within its floor, so a floor cannot be shrunk past them.
- A door fits on its wall and does not overlap another door.
- A shelf may touch walls and other shelves but not overlap them. A wall covers its thickness
  on both sides of its line and past its ends.

A change that would break a rule is refused.

### Locks

- Opening a building in the editor locks it to one Administrator. Every shelf view in the
  building shows "Building being edited by <name>", with its Edit mode and Mark audited
  disabled.
- The editor cannot be opened while any shelf in the building is being edited.
- Closing the editor releases the lock. After 5 minutes without an action, the editor closes
  and releases it.

## Shelf identity

**Status: partly built:** IDs and Shelf entries.

- A shelf's ID is assigned by shelver and never changes while the shelf exists, including
  across a [load](../accounts.md#recovery).
- Each shelf has a Shelf entry in the store. See [data.md](../data.md#shelves-in-shopify).
- **ID tag:** applied once to the shelf and never moved. Shows a QR code of the ID and the ID's
  number. Scanning it opens the shelf's [view](shelf-view.md), which says when the shelf has
  been deleted.
- Printing tags is left to the organization.
- **Name label:** shows the shelf's name, and changes only when the shelf is renamed.

## Shelf rules

**Status: built,** except history.

- A shelf is created anywhere on a floor and can be moved anywhere on that floor. A move keeps
  its ID, tag, history, and variants.
- **Name:** typed by an Administrator, at most 50 characters, unique across all buildings
  ignoring case, for example `B6`.
- A shelf has a width and depth in decimal feet, 0.5–100 ft, and a front along one of its
  width sides.
- A shelf rotates in 90-degree steps. Its front is clearly marked wherever the shelf is drawn.
- A shelf's level count, 1–20, is set when it is created and can be changed later. Levels are
  numbered from 1 at the bottom. Lowering the count removes the top levels and moves their
  variants to the unplaced area.
- Creating a shelf creates its Shelf entry first; renaming it or changing its level count
  updates the entry first. If the store refuses, nothing changes. Saving a shelf then rewrites
  its variants' printable locations. See [data.md](../data.md#shelves-in-shopify).
- Deleting a shelf takes it off every variant on it, then deletes its entry, and keeps its
  history. Variants on no other shelf then appear in the No location list on
  [Home](home.md).

## Deleting a building

**Status: planned.**

- Deleting a building deletes its shelves, following the [shelf rules](#shelf-rules).
- The confirmation shows how many shelves and variants are affected, and requires typing the
  building's name.
