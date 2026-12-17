# Data

## Ownership

Each piece of data has exactly one owner. shelver never keeps its own authoritative copy of
data the store owns.

| Data | Owner |
|---|---|
| Products and variants: title, SKU, image, total quantity | Store |
| Which shelves each variant is on, and on which levels | Store, written only by shelver |
| Buildings, floors, walls, doors, stairs | shelver |
| Rooms | shelver |
| Shelves: ID, room, position, name, placement on the floor, width, depth, front, rotation, level count | shelver; room, position, name, and level count are copied to the shelf's Shelf entry |
| Change history and audit records | shelver |
| User accounts | shelver |

## Store interface

**Status: built.**

shelver supports Shopify only. It talks to the store through one C# interface, `IStore`, which
`ShopifyStore` implements with the GraphQL Admin API. Automated tests and CI use an in-memory
fake of the interface instead of a live store.

The interface can:

- Find variants by product title, variant title, or SKU, and read variants by ID: title, SKU,
  image, total quantity, and the shelves each is on.
- List the variants on a shelf, and the variants on no shelf.
- Replace the whole list of shelves for up to 25 variants at once, the most Shopify allows.
- Create the Shelf and location field definitions.
- Create, update, and delete Shelf entries.

IDs are Shopify's global IDs, such as `gid://shopify/Metaobject/123`.

Shopify cannot search variants by a metafield, so finding the variants on no shelf reads every
variant. Its search matches whole words and word beginnings across several fields, including
the vendor.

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

**Status: built, except the Shelf entry's Levels field and the levels field.**

At startup, shelver creates three definitions in the store if they are missing:

- **Shelf** metaobject, owned by shelver as an app type (`$app:shelf`) that staff can only
  read. Shelves are created, changed, and deleted only through shelver. One entry per shelf,
  holding a copy of shelver's values so staff can read them in the admin and in exports:

  | Field | Type | Required |
  |---|---|---|
  | Room | Single line text, the room's name | Yes |
  | Position | Integer | Yes |
  | Name | Single line text, Room followed by Position, for example `A5` | Yes |
  | Levels | Integer, the shelf's level count | Yes |

- **Location field:** a variant metafield holding a list of references to the Shelf entries
  the variant is on. Owned by shelver in its app namespace, so staff can only read it.
- **Levels field:** a variant metafield holding JSON that maps a Shelf entry's ID to
  the variant's levels on that shelf, for example `{"gid://shopify/Metaobject/123": [1, 3]}`.
  Owned like the location field. Levels are numbered from 1 at the bottom.

Rules:

- A shelf's ID is shelver's own. Its entry's Shopify ID is stored with it.
- The location and levels fields are always written together, in one call, so they cannot
  disagree. A shelf in the location field with no levels means the variant is unplaced on it.
  Levels for a shelf not in the location field are ignored and dropped at the next write.
- Creating a shelf creates its entry. Any change to its room or position updates only the
  entry; variants follow the reference. Deleting the shelf deletes the entry.
- Shopify removes a deleted entry from every location field that references it, so shelver
  does not. How references behave in the admin and in exports is open in
  [#22](https://github.com/jhayden02/shelver/issues/22).

## Sync rules

**Status: partly built: everything except refreshing when a floor or shelf is opened, and
loading a save.**

- Only shelver writes location and levels fields. Before any write, shelver reads the
  variant's current fields, applies its change, and writes both back whole.
- Writes are sent in groups of up to 25 variants, the most Shopify allows in one call. Each
  group is written completely or not at all. The first group that fails stops the rest, and
  shelver reports which variants were written and which were not.
- A shelf's contents are changed only by the user [editing](pages/shelf-view.md#editing) it,
  and a building's shelves only while no one is editing them.
- Writes run one at a time. A variant on several shelves can be edited from each of them at
  once, and every write changes its whole list.
- shelver refreshes products and quantities from the store when a floor or shelf is opened. It
  does not receive push notifications, because a locally hosted install has no public address
  for webhooks.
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
