/***********************************************************************************************
*
*   ShelfViewModel.cs
*
*   Copyright (c) 2026 Josh Hayden (@jhayden02)
*
*   shelver is free software: you can redistribute it and/or modify
*   it under the terms of the GNU General Public License v3.0 as published
*   by the Free Software Foundation.
*
*   shelver is distributed in the hope that it will be useful,
*   but WITHOUT ANY WARRANTY; without even the implied warranty of
*   MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
*   GNU General Public License for more details.
*
*   You should have received a copy of the GNU General Public License
*   along with this program.  If not, see <https://www.gnu.org/licenses/>.
*
***********************************************************************************************/


using Shelver.Store;

namespace Shelver.Models;

// The shelf view shows each appearance of a variant on the shelf: once for each of its levels
// there, or once in the unplaced area when it has none.
public class ShelfViewModel
{
    public Shelf Shelf { get; set; } = new Shelf();

    // These lead back to the shelf's floor on Home.
    public int BuildingId { get; set; }
    public int FloorNumber { get; set; }

    // This is the shelf's last audit as text, such as "Last audited 4 hours ago by josh".
    public string LastAudit { get; set; } = "";

    public bool IsEditing { get; set; }
    public bool IsAdding { get; set; }
    public List<ShelfAppearance> Appearances { get; set; } = new List<ShelfAppearance>();

    // This names every shelf by its store entry ID, for listing a variant's other shelves.
    public Dictionary<string, string> ShelfNamesByEntryId { get; set; } = new Dictionary<string, string>();

    public string? Search { get; set; }
    public List<StoreVariant> SearchResults { get; set; } = new List<StoreVariant>();

    // This is why the search could not be answered, if so. It shows with the results.
    public string? SearchProblem { get; set; }

    // This is why the last change or the store's variants could not be loaded, if so.
    public string? Problem { get; set; }

    // A level above the shelf's level count is shown in the unplaced area, so nothing is
    // hidden. Moving a level count down normally takes variants off those levels first.
    public List<ShelfAppearance> AppearancesOnLevel(int level)
    {
        return Appearances.Where((ShelfAppearance appearance) => (appearance.Level >= 1 && appearance.Level <= Shelf.LevelCount ? appearance.Level : 0) == level).ToList();
    }

    // This lists the variant's other shelves by name, in name order.
    public List<string> OtherShelfNames(StoreVariant variant)
    {
        return variant.Shelves.Where((ShelfPlacement placement) => placement.ShelfId != Shelf.StoreEntryId).Select((ShelfPlacement placement) => ShelfNamesByEntryId.GetValueOrDefault(placement.ShelfId)).OfType<string>().Order(StringComparer.OrdinalIgnoreCase).ToList();
    }
}

// Level 0 means the variant is unplaced on the shelf.
public class ShelfAppearance
{
    public StoreVariant Variant { get; set; } = new StoreVariant();
    public int Level { get; set; }

    // This is what a selected appearance posts, the variant's ID and the level.
    public string SelectionValue => $"{Variant.Id}|{Level}";
}
