# shelver design

These documents describe what shelver does and why it is built the way it is. They are
written before each feature is built (hopefully) and updated in the same commit whenever
its behavior changes. Setup and deployment instructions are not covered here.

## Status markers

Most of shelver is still being designed, so every behavior is marked:

- **Built:** works in the current code and is covered by tests.
- **Planned:** decided, but not built yet.

Unsettled decisions are tracked as GitHub issues.

## Purpose

shelver is a visual frontend over a Shopify store's inventory. Its main purpose is to keep
each variant's [printable location](data.md#shelves-in-shopify) current: a plain text field
that any other app can read, mostly packing slip printers. It also shows where shelves
physically are in a building and which variants sit on each shelf, so users can:

- Find which shelf holds a variant.
- Audit a shelf by comparing it, level by level, against what the store says is on it.
- Change a shelf's variants, and rearrange shelves, without editing variants by hand in the
  store.

The store remains the system of record for inventory. shelver adds the spatial knowledge the
store does not have and also enforces a certain way of interacting with the inventory layout.

## Concepts

- **Building:** a named site such as "Main Office" or "Warehouse," created and saved as a
  whole, used only for organization.
- **Floor:** one level of a building, numbered 1, 2, 3 upward. Each floor has its own size,
  structure, and shelves.
- **Structure:** a floor's walls and doors.
- **Shelf:** one physical shelving unit on a floor, with a permanent ID assigned by shelver and
  a copy of its details in the store as a Shelf entry. It has a width, a depth, a front, a
  number of levels, and a name typed by an Administrator, for example `B6`.
- **Level:** one tier of a shelf, such as a shelf board, drawer, or top surface, numbered from
  1 at the bottom. A variant's place within a shelf is one or more levels; arrangement within
  a level is not tracked.
- **Product:** an item in the store, with a title and one or more variants.
- **Variant:** one version of a product, such as a size or color, with its own SKU, quantity,
  and image (the product's image when it has none). Variants are what sit on shelves, and
  variants of the same product can be on different shelves. A product without options still
  has one variant.
- **Location field:** the variant metafield listing references to the shelves a variant is
  on. This is not Shopify's own "Location," which means a whole site. See
  [data.md](data.md#shelves-in-shopify).
- **Printable location field:** the variant metafield holding a variant's shelves and levels
  as text, such as `B6-2, C1`, for other apps to print. See
  [data.md](data.md#shelves-in-shopify).
- **Unplaced:** a variant the store lists on a shelf without a level.
- **No location:** a variant the store lists on no shelf at all.
- **Edit:** the shelf view's Edit mode, for adding, removing, moving, and copying variants on
  a shelf. Variants are only ever changed from a shelf view.
- **Audit:** a recorded confirmation by one user that a shelf matches shelver at that moment.

## Documents

- [data.md](data.md): what the store owns, what shelver owns, and how they stay in sync.
- [history.md](history.md): change history and audit records.
- [accounts.md](accounts.md): roles, permissions, and recovery.
- [architecture.md](architecture.md): technical constraints and stack.
- Pages:
  - [Buildings](pages/buildings.md)
  - [Home](pages/home.md)
  - [Shelf view](pages/shelf-view.md)
  - [Users](pages/users.md)
- Early designs, kept for reference:
  - [Site Wireframe](designs/site_wireframe.drawio.png)
  - [Home View](designs/home_view.drawio.png)
