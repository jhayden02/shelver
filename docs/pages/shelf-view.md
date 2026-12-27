# Shelf view

**Status: built.**

A full-screen view of one shelf for auditing and rearranging its variants. Available to
Auditors and Administrators. Designed for a tablet.

## Navigation

- Each shelf has its own address, `/Shelves/{id}`, where `id` is the shelf's ID, so it can be
  bookmarked or linked, and the browser's back button works.
- Tapping a shelf on [Home](home.md) or [Shelves](shelves.md) opens its view.
- Show location opens the shelf's floor on Home with the shelf
  [highlighted](home.md#floor-view), however the shelf was opened, including while editing.
- An ID with no shelf shows "There is no shelf with this ID. It may have been deleted."

## Layout

- The view fits the screen between the site's top bar and footer. When the shelf is taller,
  its levels scroll below its name and bar. A change keeps the scroll position.
- The shelf is drawn as its levels, top to bottom, each listing its variants sorted by title,
  then SKU. A variant on several levels appears on each.
- Each variant is a tile with its picture and SKU, side by side and wrapping onto new lines,
  like the shelf itself. Tiles stretch so each full row fills the level's width.
- While not editing, tapping a tile selects it, and its title, quantity, and other shelves
  open in a strip across the level below its row, with a link that opens the variant in the
  store's admin in a new tab. Only one tile is selected at a time; tapping it again closes
  it. A variant on several shelves shows the store's total quantity. See
  [data.md](../data.md#quantities).
- An **unplaced** area holds variants the store lists on this shelf without a level.
  Placing them is optional.

## Editing

A **Shelf mode** switch beside Show location shows **View** and **Edit**, with the current
mode filled: View in the primary color, Edit in orange. Any number of users can edit the same
shelf at once.

While editing:

- **Select:** tap a variant to select that appearance of it. A variant on several levels can
  have one level selected and not another. Any number can be selected, and selected tiles do
  not open.
- A bar between the shelf's name and its levels holds **Add**, **Remove**, **Move**, and
  **Copy**. Move, Copy, and Remove are greyed out until a variant is selected, and Add while
  any is.
- Choosing Move or Copy turns the level headings into targets and greys out everything else,
  so the selection cannot change. **Cancel** takes the choice back. Tapping a heading applies
  the choice:
  - **Move** takes them off their levels and puts them on the tapped level, or in the unplaced
    area. A variant left on no level is unplaced.
  - **Copy** adds the tapped level to the selected variants, keeping their current levels. The
    unplaced area is not a target for Copy.
- **Remove** removes the selected appearances. A variant with none left on this shelf comes
  off it, and if it is on no other shelf, it shows "No shelf" on [Products](products.md).
- **Add** opens a search of every variant by title or SKU in place of the levels, and greys
  out the rest of the bar. Results follow the search as it is typed. Every match shows, or
  every variant while the search is empty, each with the shelves it is on, or that it is on
  none, in a list that scrolls like the levels. Added variants arrive unplaced. The search
  stays open for more adds until its **Done**. Adding a variant deleted from the store since
  the search says so.

To move a variant to another shelf, remove it here, switch to View, then add it from the other
shelf's view.

Every change is saved as it is made and written to the store following the
[sync rules](../data.md#sync-rules). Edits do not require an audit.

## Auditing

**Audit**, in View mode, records that the signed-in user checked the shelf and it matches the
view exactly. It asks for confirmation first, and changes nothing else.

- The shelf's name shows how long ago it was last audited and by whom, such as "Last audited
  4 hours ago by josh", or "Never audited". Each audit replaces the last; older audits are not
  kept.
- If something needs fixing, edit, switch to View, then audit.
- Quantities are the store's totals, so they can only be checked where the whole quantity is
  on this shelf.
