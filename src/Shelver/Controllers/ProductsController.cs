/***********************************************************************************************
*
*   ProductsController.cs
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


using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shelver.Data;
using Shelver.Models;
using Shelver.Store;

namespace Shelver.Controllers;

// Every signed-in user may use Products. It reads the variants from shelver's copy of the
// store, as the shelf view's Add does. The search, sort, and chosen variant are kept in the
// address, so the back button returns to them.
public class ProductsController : Controller
{
    private readonly ShelverDbContext _database;
    private readonly VariantCatalog _catalog;

    public ProductsController(ShelverDbContext database, VariantCatalog catalog)
    {
        _database = database;
        _catalog = catalog;
    }

    // The check for changes runs in the background, so the results come from the copy as it is.
    [HttpGet("Products")]
    public async Task<IActionResult> Index(string? search, string? sort, string? variant)
    {
        ProductsViewModel model = new ProductsViewModel { Search = search, Sort = sort == "status" ? "status" : "name", VariantId = variant };
        if (variant == null)
        {
            _ = _catalog.CheckForChangesAsync();
            await FindAsync(model);
        }
        else
        {
            await ShowVariantAsync(model, variant);
        }
        return View(model);
    }

    // This returns only the results, which the page shows as the search is typed.
    [HttpGet("Products/Results")]
    public async Task<IActionResult> Results(string? search, string? sort)
    {
        ProductsViewModel model = new ProductsViewModel { Search = search, Sort = sort == "status" ? "status" : "name" };
        await FindAsync(model);
        return PartialView("_ProductResults", model);
    }

    // Sorted by status, variants on no shelf come first, then those unplaced on some shelf,
    // then those placed on every shelf they are on. Each group is in name order.
    private async Task FindAsync(ProductsViewModel model)
    {
        try
        {
            List<StoreVariant> found = await _catalog.SearchAsync((model.Search ?? "").Trim());
            List<StoreVariant> byName = found.OrderBy((StoreVariant variant) => variant.ProductTitle).ThenBy((StoreVariant variant) => variant.VariantTitle).ThenBy((StoreVariant variant) => variant.Sku).ToList();
            model.Results = model.Sort == "status" ? byName.OrderBy(StatusRank).ToList() : byName;
        }
        catch (Exception exception) when (StoreFailure.Is(exception))
        {
            model.Problem = $"The store's variants could not be read. {exception.Message}";
        }
    }

    // A shelf the variant names that shelver no longer has is left out.
    private async Task ShowVariantAsync(ProductsViewModel model, string variantId)
    {
        try
        {
            model.Variant = await _catalog.FindAsync(variantId);
        }
        catch (Exception exception) when (StoreFailure.Is(exception))
        {
            model.Problem = $"The store's variants could not be read. {exception.Message}";
            return;
        }
        if (model.Variant == null)
        {
            model.Problem = "That variant no longer exists in the store.";
            return;
        }
        List<string> entryIds = model.Variant.Shelves.Select((ShelfPlacement placement) => placement.ShelfId).ToList();
        Dictionary<string, Shelf> shelvesByEntryId = await _database.Shelves.Where((Shelf shelf) => entryIds.Contains(shelf.StoreEntryId)).ToDictionaryAsync((Shelf shelf) => shelf.StoreEntryId);
        List<int> floorIds = shelvesByEntryId.Values.Select((Shelf shelf) => shelf.FloorId).ToList();
        Dictionary<int, Floor> floorsById = await _database.Floors.Where((Floor floor) => floorIds.Contains(floor.Id)).ToDictionaryAsync((Floor floor) => floor.Id);
        Dictionary<int, string> buildingNamesById = await _database.Buildings.ToDictionaryAsync((Building building) => building.Id, (Building building) => building.Name);
        model.Shelves = model.Variant.Shelves.Where((ShelfPlacement placement) => shelvesByEntryId.ContainsKey(placement.ShelfId)).Select((ShelfPlacement placement) => ToProductShelf(shelvesByEntryId[placement.ShelfId], placement.Levels, floorsById, buildingNamesById)).ToList();
    }

    private static ProductShelf ToProductShelf(Shelf shelf, List<int> levels, Dictionary<int, Floor> floorsById, Dictionary<int, string> buildingNamesById)
    {
        Floor floor = floorsById[shelf.FloorId];
        string levelsText = levels.Count == 0 ? "Unplaced" : $"{(levels.Count == 1 ? "Level" : "Levels")} {string.Join(", ", levels)}";
        return new ProductShelf { Id = shelf.Id, Name = shelf.Name, BuildingName = buildingNamesById[floor.BuildingId], FloorNumber = floor.Number, Levels = levelsText };
    }

    private static int StatusRank(StoreVariant variant)
    {
        if (variant.Shelves.Count == 0)
        {
            return 0;
        }
        return variant.Shelves.Any((ShelfPlacement placement) => placement.Levels.Count == 0) ? 1 : 2;
    }
}
