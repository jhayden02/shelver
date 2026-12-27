# Data

## Ownership

Each piece of data has exactly one owner. shelver never keeps its own authoritative copy of
data the store owns.

| Data | Owner |
|---|---|
| Products and variants: title, SKU, image, total quantity | Store |
| Which shelves each variant is on, and on which levels | Store, written only by shelver |
| Each variant's printable location | Store, written only by shelver from shelf names |
| Buildings, floors, walls, doors | shelver |
| Shelves: ID, name, placement on the floor, width, depth, front, rotation, level count | shelver; name and level count are copied to the shelf's Shelf entry |
| Each shelf's last audit | shelver |
| User accounts | shelver |

## Store interface

**Status: built.**

shelver supports Shopify only. It talks to the store through one C# interface, `IStore`, which
`ShopifyStore` implements with the GraphQL Admin API. Automated tests and CI use an in-memory
fake of the interface instead of a live store.

The interface can:

- Read every variant, the variants changed since a given time, the number of variants, and
  variants by ID: title, SKU, image, total quantity, and the shelves each is on.
- List the variants on a shelf, and the variants on no shelf.
- Replace the whole list of shelves for up to 8 variants at once. See
  [Sync rules](#sync-rules).
- Create the Shelf, location, levels, and printable location field definitions.
- Create, update, and delete Shelf entries.

IDs are Shopify's global IDs, such as `gid://shopify/Metaobject/123`.

Shopify cannot search variants by a metafield, so finding the variants on no shelf reads every
variant.

### Connecting to Shopify

1. In the Shopify Dev Dashboard, create an app in the same organization as the store, with the
   scopes `write_products`, `write_metaobjects`, and `write_metaobject_definitions`. Release a
   version and install it on the store.
2. Set `Store:Shopify:Domain` (the store's `*.myshopify.com` domain),
   `Store:Shopify:ClientId`, and `Store:Shopify:ClientSecret` from the app's settings. In
   development, use `dotnet user-secrets set` in `src/Shelver`. Elsewhere, use environment
   variables such as `Store__Shopify__ClientSecret`. Never put the secret in a file in the
   repository.

shelver gets an access token with the client credentials grant and renews it before it
expires every 24 hours. It does not start if a setting is missing or the domain is not a
`*.myshopify.com` domain.

Development uses a development store and production the live store, set apart by user secrets
and environment variables. The tests in `ShopifyStoreTests` run against the store in user
secrets, are skipped when none is set, and refuse to run against a store that is not a
development store. CI runs them against the development store in the repository secrets
`SHOPIFY_DOMAIN`, `SHOPIFY_CLIENT_ID`, and `SHOPIFY_CLIENT_SECRET`, one run at a time.

## Shelves in Shopify

**Status: built.**

At startup, shelver creates four definitions in the store if they are missing:

- **Shelf** metaobject, owned by shelver as an app type (`$app:shelf`) that staff can only
  read. Shelves are created, changed, and deleted only through shelver. One entry per shelf,
  holding a copy of shelver's values. The admin does not list these entries; see
  [#22](https://github.com/jhayden02/shelver/issues/22):

  | Field | Type | Required |
  |---|---|---|
  | Name | Single line text, the shelf's name, for example `B6` | Yes |
  | Levels | Integer, the shelf's level count | Yes |

- **Location field:** a variant metafield holding a list of references to the Shelf entries
  the variant is on. Owned by shelver in its app namespace, so staff can only read it.
- **Levels field:** a variant metafield holding JSON that maps a Shelf entry's ID to
  the variant's levels on that shelf, for example `{"gid://shopify/Metaobject/123": [1, 3]}`.
  Owned like the location field. Levels are numbered from 1 at the bottom.
- **Printable location field:** a variant metafield, `shelver.location`, holding the
  variant's shelves as text in name order, each with its levels, for example
  `B6-2, B6-3, C1`. A shelf the variant is unplaced on shows its name alone. Other apps
  cannot read app-owned data
  ([Shopify changelog](https://shopify.dev/changelog/posts/public-access-for-app-owned-metafields-and-metaobjects-is-now-disabled)),
  so this is what packing slip apps print. The merchant owns it, so staff can edit it, but
  shelver overwrites it at its next write to the variant. A variant on no shelf has no value.

Rules:

- A shelf's ID is shelver's own. Its entry's Shopify ID is stored with it.
- The location, levels, and printable location fields are always written together, in one
  call. A shelf in the location field with no levels means the variant is unplaced on it.
  Levels for a shelf not in the location field are ignored and dropped at the next write.
- Creating a shelf creates its entry. Saving a shelf's changes updates its entry, then rewrites
  every variant on it so the printable location shows its current name. Saving again retries
  variants a failed rewrite missed.
- Deleting a shelf first takes it off every variant on it, then deletes its entry. If taking it
  off fails, the shelf is not deleted, and deleting again finishes the job.
- How references behave in exports is open in
  [#22](https://github.com/jhayden02/shelver/issues/22).

## Sync rules

**Status: partly built: everything except loading a save. A shelf view reads its variants
from the store each time it is opened.**

- Only shelver writes location, levels, and printable location fields. Before any write,
  shelver reads the variant's current fields, applies its change, and writes all three back
  whole.
- Writes are sent in groups of up to 8 variants: each variant is three fields, and Shopify
  writes at most 25 in one call. Each group is written completely or not at all, except that
  Shopify refuses empty text, so an empty printable location is deleted in the same request
  and is deleted even if the rest of the group is refused. The first group that fails stops
  the rest, and shelver reports which variants were written and which were not.
- A shelf's contents are changed by the user [editing](pages/shelf-view.md#editing) it, and
  by the [building editor](pages/buildings.md#shelf-rules) when the shelf is renamed, loses
  levels, or is deleted.
- Nothing is locked. Writes run one at a time, and each applies its change to the store's
  current fields, so users editing the same shelf or variant at once do not undo each other's
  changes.
- shelver reads products and quantities from the store each time a shelf view is opened. It
  does not receive push notifications, because a locally hosted install has no public address
  for webhooks.
- The Add search and [Products](pages/products.md) search a copy of every variant that shelver
  keeps in memory, not in its database. The copy is read in full at startup. Each time Add or
  Products opens, shelver asks the store in the background for the variants and products changed
  since its last check, and for the number of variants, and reads the whole copy again if the
  number differs. Every write updates the copy. The copy is only read: a change always reads
  the variant from the store first.
- Loading a save overwrites every location field from the save. See
  [Recovery](accounts.md#recovery).

## Quantities

shelver displays quantities and never changes them. The store tracks quantity per site, not
per shelf, so for a variant on several shelves shelver can only show the total. The shelf view
shows that total and lists the variant's other shelves.

## Units

**Status: built.**

All lengths are stored as whole millimeters and entered and shown in decimal feet. A foot is
exactly 304.8 mm.
