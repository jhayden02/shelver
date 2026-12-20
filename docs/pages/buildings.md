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
  size and no offset.

A new building opens in the editor on floor 1 and appears on [Home](home.md) at once.
Everything here except the number of floors can be changed later.

## Floors

**Status: built.**

- Numbered 1, 2, 3 upward.
- Each has its own width, height, and offset within the building's shared coordinates, so a
  point on one floor is directly above the same point on the floor below. Sizes are 3–3,000
  ft; offsets are 0–3,000 ft right and down.
- The number of floors never changes. A building created with the wrong count is deleted and
  created again.

## Editor

**Status: partly built:** the floor picker, step 1, and walls.

Edits one floor at a time, with a floor picker, in three steps. Layers from other steps stay
visible but faded and cannot be clicked.

1. **Size and floors:** each floor's size and offset.
2. **Walls and doors:**
   - Walls are horizontal or vertical segments. "Add wall" drops one across the middle of the
     floor. Dragging a wall moves it, and dragging a selected wall's end resizes it. Positions
     snap to a 6-inch grid, or to the floor's edges and other walls' ends. Delete deletes the
     selected wall.
   - Doors are single or double. Each sits on a wall, positioned along it, and is deleted
     with it.
3. **Shelves.**

Dragging and resizing use one hand-written script on the server-rendered SVG; each change is
saved through a controller action.

### Rules

- Every wall, door, and shelf lies within its floor, so a floor cannot be shrunk past them.
- A door fits on its wall and does not overlap another door.
- A shelf cannot overlap a wall.

A change that would break a rule is refused.

### Locks

- Opening a building in the editor locks it to one Administrator. Every shelf view in the
  building shows "Building being edited by <name>", with Edit and Mark audited disabled.
- The editor cannot be opened while any shelf in the building is being edited.
- Closing the editor releases the lock. After 5 minutes without an action, the editor closes
  and releases it.

## Shelf identity

**Status: planned.**

- A shelf's ID is assigned by shelver and never changes while the shelf exists, including
  across a [load](../accounts.md#recovery).
- Each shelf has a Shelf entry in the store. See [data.md](../data.md#shelves-in-shopify).
- **ID tag:** applied once to the shelf and never moved. Shows a QR code of the ID and the ID's
  number. Scanning it opens the shelf's [view](shelf-view.md), which says when the shelf has
  been deleted.
- Printing tags is left to the organization.
- **Name label:** shows the shelf's name, and changes only when the shelf is renamed.

## Shelf rules

**Status: planned.**

- A shelf is created anywhere on a floor and can be moved anywhere on that floor. A move keeps
  its ID, tag, history, and variants.
- **Name:** typed by an Administrator, unique across all buildings, for example `B6`.
- A shelf has a width and depth in decimal feet, and a front along one of its width sides.
- A shelf rotates in 90-degree steps. Its front is clearly marked wherever the shelf is drawn.
- A shelf's level count is set when it is created and can be changed later. Levels are
  numbered from 1 at the bottom. Lowering the count removes the top levels and moves their
  variants to the unplaced area.
- Renaming a shelf or changing its level count updates its Shelf entry.
- Deleting a shelf deletes its entry and keeps its history. Variants on no other shelf then
  appear in the No location list on [Home](home.md).

## Deleting a building

**Status: planned.**

- Deleting a building deletes its shelves, following the [shelf rules](#shelf-rules).
- The confirmation shows how many shelves and variants are affected, and requires typing the
  building's name.
