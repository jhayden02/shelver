# Products

**Status: built.**

Finding which shelves hold a variant. Available to Auditors and Administrators. Designed for a
phone.

- `/Products` lists every variant, with its printable location or "No shelf". Typing searches
  by title or SKU as you type, from shelver's [copy](../data.md#sync-rules) of the store.
- The page fits the screen: the search stays in view and the results scroll below it.
- A switch sorts by Name or Status, kept in the address with the search.
  - **Name**, the default: product title, then variant title, then SKU.
  - **Status:** No location first, then unplaced on some shelf, then placed, by name within
    each.
- Tapping a variant shows it over its shelves, each with its levels, building, and floor, or
  "No shelf". Tapping a shelf opens its [view](shelf-view.md). Back returns to the results.
