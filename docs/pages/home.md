# Home

The everyday view for finding products and choosing shelves to audit. Available to Auditors
and Administrators. Designed for a tablet.

## Floor view

**Status: partly built: everything except the sorted lists.**

- `/` shows "No buildings yet" while there are no buildings, with a link to Buildings for
  Administrators.
- Links choose a building and floor, as `/?building={id}&floor={number}`, so the back button
  works. The default is floor 1 of the first building by name. Buildings appear as soon as
  they are created.
- Floor links show only when the building has more than one floor.
- The floor is drawn with its walls, doors, and shelves, as in the
  [Buildings editor](buildings.md), scaled to fit the screen. Tapping a shelf opens its
  [shelf view](shelf-view.md).
- Shelves can be listed and sorted by last adjusted or last audited, from
  [history](../history.md).

## Product search

**Status: planned.**

- Searching by product title or SKU highlights every shelf the product is on.
- A product on several shelves highlights all of them.

## No location

**Status: planned.**

A list of variants the store lists on no shelf. It opens full screen like a shelf view. A
variant is given a shelf by adding it from that shelf's [view](shelf-view.md#editing).
