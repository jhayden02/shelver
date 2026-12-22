# Shelf view

**Status: partly built: everything except locks, history, and auditing.**

A full-screen view of one shelf for auditing and rearranging its variants. Available to
Auditors and Administrators. Designed for a tablet.

## Navigation

- Each shelf has its own address, `/Shelves/{id}`, where `id` is the shelf's ID, so it can be
  bookmarked or linked, and the browser's back button works.
- Tapping a shelf on [Home](home.md) opens its view.
- A visible back link always returns to the shelf's floor on Home, however the shelf was
  opened, including while editing.
- An ID with no shelf shows "There is no shelf with this ID. It may have been deleted."

## Layout

- The shelf is drawn as its levels, top to bottom, each listing its variants sorted by title,
  then SKU. A variant on several levels appears on each.
- Each variant is a tile with its picture and SKU, side by side and wrapping onto new lines,
  like the shelf itself.
- While not editing, tapping a tile selects it, and it widens to show its title, quantity,
  and other shelves. Only one tile is selected at a time; tapping it again closes it. A
  variant on several shelves shows the store's total quantity. See
  [data.md](../data.md#quantities).
- An **unplaced** area holds variants the store lists on this shelf without a level.
  Placing them is optional.

## Editing

A **Shelf mode** switch beside the back link shows **View** and **Edit**, with the current
mode filled: View in the primary color, Edit in orange. Switching to Edit locks the shelf to
the signed-in user. A user can edit one shelf at a time.

- Other users see the same view, with Edit disabled and "Being edited by <name>" above the
  shelf.
- Switching to **View** ends the edit and releases the lock. Leaving the page another way
  keeps the lock until the 5-minute timeout below.
- After 5 minutes without an action, the edit ends as if switched to View.
- Edit is disabled while the shelf's building is open in the
  [Buildings editor](buildings.md#locks).

While editing:

- **Select:** tap a variant to select that appearance of it. A variant on several levels can
  have one level selected and not another. Any number can be selected, and selected tiles do
  not widen.
- A bar between the shelf's name and its levels holds **Add**, **Remove**, **Move**, and
  **Copy**. It stays at the top of the screen. Move, Copy, and Remove are greyed out until
  a variant is selected, and Add while any is.
- Choosing Move or Copy turns the level headings into targets and greys out everything else,
  so the selection cannot change. **Cancel** takes the choice back. Tapping a heading applies
  the choice:
  - **Move** takes them off their levels and puts them on the tapped level, or in the unplaced
    area. A variant left on no level is unplaced.
  - **Copy** adds the tapped level to the selected variants, keeping their current levels. The
    unplaced area is not a target for Copy.
- **Remove** removes the selected appearances. A variant with none left on this shelf comes
  off it, and if it is on no other shelf, it appears in the No location list on Home.
- **Add** opens a search of every variant by title or SKU just below the bar, and greys out
  everything else. The first 50 results show, each with the shelves it is on, or that it is
  on none. Added variants arrive unplaced. The search stays open for more searches and adds
  until its **Done**.

To move a variant to another shelf, remove it here, switch to View, then add it from the other
shelf's view.

Every change is saved as it is made, recorded in the [change history](../history.md), and
written to the store following the [sync rules](../data.md#sync-rules). Edits do not require
an audit.

## Auditing

**Mark audited** records that the signed-in user confirmed this shelf matches the view. It is
available only while the shelf is not being edited. If something needs fixing, edit, switch
to View, then mark it audited. See [history.md](../history.md#audits).
