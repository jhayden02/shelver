# Accounts

Everyone signs in. Accounts are managed by ASP.NET Core Identity and stored in shelver's
database.

## Roles

**Status: built for the pages that exist.**

| | Auditor | Administrator |
|---|---|---|
| Home, product search, No location list | Yes | Yes |
| Shelf view: add, remove, move, and copy variants | Yes | Yes |
| Mark shelves audited | Yes | Yes |
| Buildings: create, delete, edit structure | No | Yes |
| Shelves: add, move, rename, delete, change levels | No | Yes |
| Users | No | Yes |

Permissions are enforced on the server for each controller. Hiding a navigation link is a
convenience only; visiting a forbidden address directly is still denied.

## Sign-in

**Status: built.**

- Accounts have a username and a PIN of exactly 6 digits.
- The sign-in page lists every active account. Choosing one asks for its PIN, entered on the
  device's own number pad or typed on a keyboard.
- Five wrong PINs in a row lock the account for 5 minutes.

## Deactivation

**Status: built.**

Accounts cannot be deleted in the app, only deactivated, so their history stays linked to
them. Only `reset_all.py` deletes accounts, along with everything else. See
[history.md](history.md#users-in-history).

## Sign-out

**Status: built.**

A user is signed out when the browser closes, or when either time limit runs out:

| | Auditor | Administrator |
|---|---|---|
| Idle | 15 minutes | 1 hour |
| Since sign-in | 12 hours | 12 hours |

- The limits follow the account's role, whatever the device, and are set in `appsettings.json`.
- There is no "Remember me."
- Browsers that restore sessions when reopened, and tablets that never fully close, stay signed
  in until a limit runs out.

## Recovery

**Status: `reset_admin.py` is built. The other scripts are planned.**

Some problems cannot be fixed from inside the app, for example when the only Administrator
forgets their PIN, or when everything has to be reset or restored.

Recovery uses a command-line mode of the app, which runs on the server and exits without
starting the website. Only someone with access to the machine can run it. The tool scripts in
`tools/` wrap these commands; they never write to the database themselves, so Identity always
handles PIN hashing.

- `reset_admin.py`: creates an Administrator, or resets one's PIN. Other accounts are
  untouched. Also used to create the first Administrator.
- `reset_buildings.py`:
  1. Deletes the Shelf, Location, Levels, and Shelf location definitions from the store, which
     also deletes every Shelf entry and every variant's location, levels, and printable
     location values. This step does not
     open or migrate the database, so a broken migration cannot block it.
  2. Deletes every building and everything in it, including its shelves, change history, and
     audits. Accounts are untouched.
- `reset_all.py`: runs `reset_buildings.py`, then deletes every account and creates a new
  Administrator.
- `save_state.py`: writes one save file holding everything:
  - A copy of shelver's database: accounts, buildings, shelves, history, and audits.
  - Every variant's location and levels values.
- `load_state.py`: restores a save, overwriting both shelver and the store:
  1. Runs `reset_buildings.py`.
  2. Restores the database copy. The app's normal startup migrations bring it up to date.
  3. Recreates the definitions, and each shelf's Shelf entry from shelver's data. Shopify
     gives each entry a new ID, which is stored with its shelf.
  4. Writes every variant's location, levels, and printable location fields, with old entry
     IDs replaced by new ones. Variants deleted since the save are skipped and listed.

  Everything reverts to its state at the save, including accounts deactivated since. Shelf
  IDs, and so ID tags, are unchanged.

Saving and loading require the app to be stopped. A save only loads into the store it came
from. The save file holds PIN hashes and store data, so it must be kept private. Shopify
credentials are not in it, because they are deployment configuration.

These scripts replace the current `reset_database.py`.
