/***********************************************************************************************
*
*   ShelvesController.cs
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


using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shelver.Data;
using Shelver.Models;
using Shelver.Store;

namespace Shelver.Controllers;

// Every signed-in user is an Auditor or an Administrator, and both may use the shelf view.
// Selected variants are posted as appearances, each a variant's ID and a level, where level 0
// is the unplaced area. Every change redirects back to the view while editing.
public class ShelvesController : Controller
{
    private const string ProblemKey = "ShelfProblem";

    // This matches the longest name the shelf form allows.
    private const int MaxShelfNameLength = 50;

    private readonly ShelverDbContext _database;
    private readonly IStore _store;
    private readonly VariantShelfWriter _writer;
    private readonly VariantCatalog _catalog;
    private readonly UserManager<ShelverUser> _userManager;
    private readonly TimeProvider _clock;

    public ShelvesController(ShelverDbContext database, IStore store, VariantShelfWriter writer, VariantCatalog catalog, UserManager<ShelverUser> userManager, TimeProvider clock)
    {
        _database = database;
        _store = store;
        _writer = writer;
        _catalog = catalog;
        _userManager = userManager;
        _clock = clock;
    }

    // Sorted by audit, shelves never audited come first, then the oldest audits. Ties, and the
    // name sort, go by name in natural order, so B6 comes before B10.
    [HttpGet("Shelves")]
    public async Task<IActionResult> Index(string? sort)
    {
        Dictionary<int, Floor> floorsById = await _database.Floors.ToDictionaryAsync((Floor floor) => floor.Id);
        Dictionary<int, string> buildingNamesById = await _database.Buildings.ToDictionaryAsync((Building building) => building.Id, (Building building) => building.Name);
        List<Shelf> shelves = await _database.Shelves.Include((Shelf shelf) => shelf.LastAuditedBy).ToListAsync();
        // Ordering is stable, so audit ties stay in name order.
        List<Shelf> byName = shelves.OrderBy((Shelf shelf) => NaturalSortKey(shelf.Name), StringComparer.OrdinalIgnoreCase).ToList();
        bool sortByName = sort == "name";
        List<Shelf> sorted = sortByName ? byName : byName.OrderBy((Shelf shelf) => shelf.LastAuditedAt.HasValue).ThenBy((Shelf shelf) => shelf.LastAuditedAt).ToList();
        ShelfListViewModel model = new ShelfListViewModel
        {
            Sort = sortByName ? "name" : "audit",
            Shelves = sorted.Select((Shelf shelf) => new ShelfListItem { Id = shelf.Id, Name = shelf.Name, BuildingName = buildingNamesById[floorsById[shelf.FloorId].BuildingId], FloorNumber = floorsById[shelf.FloorId].Number, LastAudit = DescribeLastAudit(shelf) }).ToList()
        };
        return View(model);
    }

    [HttpGet("Shelves/{id:int}")]
    public async Task<IActionResult> Show(int id, bool edit = false, bool adding = false, string? search = null)
    {
        Shelf? shelf = await _database.Shelves.Include((Shelf candidate) => candidate.LastAuditedBy).SingleOrDefaultAsync((Shelf candidate) => candidate.Id == id);
        if (shelf == null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("Missing");
        }
        Floor floor = await _database.Floors.SingleAsync((Floor candidate) => candidate.Id == shelf.FloorId);
        ShelfViewModel model = new ShelfViewModel
        {
            Shelf = shelf,
            BuildingId = floor.BuildingId,
            FloorNumber = floor.Number,
            IsEditing = edit,
            IsAdding = edit && adding,
            Search = search,
            Problem = TempData[ProblemKey] as string,
            LastAudit = DescribeLastAudit(shelf),
            ShelfNamesByEntryId = await _database.Shelves.ToDictionaryAsync((Shelf candidate) => candidate.StoreEntryId, (Shelf candidate) => candidate.Name)
        };
        try
        {
            // While adding, the shelf's levels are hidden, so they are not read.
            List<StoreVariant> variants = shelf.StoreEntryId == "" || model.IsAdding ? new List<StoreVariant>() : await _store.GetVariantsOnShelfAsync(shelf.StoreEntryId);
            model.Appearances = variants.OrderBy((StoreVariant variant) => variant.ProductTitle).ThenBy((StoreVariant variant) => variant.VariantTitle).ThenBy((StoreVariant variant) => variant.Sku).SelectMany((StoreVariant variant) => ToAppearances(variant, shelf.StoreEntryId)).ToList();
        }
        catch (Exception exception) when (StoreFailure.Is(exception))
        {
            model.Problem = $"The store could not be read. {exception.Message}";
        }
        // The check runs in the background, so the search answers from the copy as it is.
        if (model.IsAdding)
        {
            _ = _catalog.CheckForChangesAsync();
            await FindAsync(model);
        }
        return View(model);
    }

    // An audit replaces the shelf's last one with the signed-in user and the current time.
    [HttpPost("Shelves/{id:int}/Audit")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Audit(int id)
    {
        Shelf? shelf = await _database.Shelves.SingleOrDefaultAsync((Shelf candidate) => candidate.Id == id);
        if (shelf == null)
        {
            return NotFound();
        }
        shelf.LastAuditedAt = _clock.GetUtcNow();
        shelf.LastAuditedByUserId = _userManager.GetUserId(User);
        await _database.SaveChangesAsync();
        return RedirectToAction(nameof(Show), new { id });
    }

    // This returns only the search's results, which the Add search shows as the user types.
    [HttpGet("Shelves/{id:int}/Search")]
    public async Task<IActionResult> Search(int id, string? search)
    {
        Shelf? shelf = await _database.Shelves.SingleOrDefaultAsync((Shelf candidate) => candidate.Id == id);
        if (shelf == null)
        {
            return NotFound();
        }
        ShelfViewModel model = new ShelfViewModel
        {
            Shelf = shelf,
            Search = search,
            ShelfNamesByEntryId = await _database.Shelves.ToDictionaryAsync((Shelf candidate) => candidate.StoreEntryId, (Shelf candidate) => candidate.Name)
        };
        await FindAsync(model);
        return PartialView("_SearchResults", model);
    }

    // Move takes the selected appearances off their levels and puts the variants on the given
    // level, or in the unplaced area when it is 0. A variant left on no level is unplaced. Copy
    // puts the selected variants on the given level too, keeping the levels they are on.
    [HttpPost("Shelves/{id:int}/Place")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Place(int id, List<string> selected, string? mode, int level)
    {
        if (mode == "move")
        {
            return await ChangeSelectedAsync(id, selected, level, 0, (List<int> levels, HashSet<int> selectedLevels) => levels.Except(selectedLevels).Append(level).Where((int kept) => kept > 0).ToList());
        }
        if (mode == "copy")
        {
            return await ChangeSelectedAsync(id, selected, level, 1, (List<int> levels, HashSet<int> selectedLevels) => levels.Append(level).ToList());
        }
        TempData[ProblemKey] = "Choose Move or Copy first.";
        return RedirectToAction(nameof(Show), new { id, edit = true });
    }

    // The selected appearances are removed. A variant left with no appearance on the shelf
    // comes off it, which the change returns as null.
    [HttpPost("Shelves/{id:int}/Remove")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int id, List<string> selected)
    {
        return await ChangeSelectedAsync(id, selected, 0, 0, (List<int> levels, HashSet<int> selectedLevels) => levels.Count == 0 || levels.All(selectedLevels.Contains) ? null : levels.Except(selectedLevels).ToList());
    }

    // An added variant arrives unplaced. One already on the shelf is left as it is.
    [HttpPost("Shelves/{id:int}/Add")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int id, string variantId, string? search)
    {
        Shelf? shelf = await _database.Shelves.SingleOrDefaultAsync((Shelf candidate) => candidate.Id == id);
        if (shelf == null)
        {
            return NotFound();
        }
        ShelfChangeResult result = await _writer.ChangeShelvesAsync(new List<string> { variantId }, (StoreVariant variant) => variant.Shelves.Append(new ShelfPlacement { ShelfId = shelf.StoreEntryId }).ToList());
        KeepProblem(result, 1);
        return RedirectToAction(nameof(Show), new { id, edit = true, adding = true, search });
    }

    // This searches the copy of the store's variants for the model's search text and keeps
    // every match, so any variant can be found from any part of its title or SKU. An empty
    // search matches every variant.
    private async Task FindAsync(ShelfViewModel model)
    {
        try
        {
            List<StoreVariant> found = await _catalog.SearchAsync((model.Search ?? "").Trim());
            model.SearchResults = found.OrderBy((StoreVariant variant) => variant.ProductTitle).ThenBy((StoreVariant variant) => variant.VariantTitle).ThenBy((StoreVariant variant) => variant.Sku).ToList();
        }
        catch (Exception exception) when (StoreFailure.Is(exception))
        {
            model.SearchProblem = $"The store's variants could not be read. {exception.Message}";
        }
    }

    // The change receives a variant's levels on this shelf and the levels selected for it,
    // and returns its new levels on this shelf, or null to take it off the shelf. The level
    // must be at least the minimum and at most the shelf's level count.
    private async Task<IActionResult> ChangeSelectedAsync(int id, List<string> selected, int level, int minimumLevel, Func<List<int>, HashSet<int>, List<int>?> change)
    {
        Shelf? shelf = await _database.Shelves.SingleOrDefaultAsync((Shelf candidate) => candidate.Id == id);
        if (shelf == null)
        {
            return NotFound();
        }
        Dictionary<string, HashSet<int>> levelsByVariant = ReadSelection(selected);
        if (level < minimumLevel || level > shelf.LevelCount)
        {
            TempData[ProblemKey] = $"Level {level} is not on this shelf.";
        }
        else if (levelsByVariant.Count == 0)
        {
            TempData[ProblemKey] = "Select variants first.";
        }
        else
        {
            ShelfChangeResult result = await _writer.ChangeShelvesAsync(levelsByVariant.Keys.ToList(), (StoreVariant variant) => ChangeLevelsOnShelf(variant.Shelves, shelf.StoreEntryId, (List<int> levels) => change(levels, levelsByVariant[variant.Id])));
            KeepProblem(result, levelsByVariant.Count);
        }
        return RedirectToAction(nameof(Show), new { id, edit = true });
    }

    // A variant that is no longer on the shelf is left as it is.
    private static List<ShelfPlacement> ChangeLevelsOnShelf(List<ShelfPlacement> shelves, string shelfId, Func<List<int>, List<int>?> change)
    {
        List<ShelfPlacement> changed = new List<ShelfPlacement>();
        foreach (ShelfPlacement placement in ShelfPlacement.MergeByShelf(shelves))
        {
            if (placement.ShelfId != shelfId)
            {
                changed.Add(placement);
                continue;
            }
            List<int>? levels = change(placement.Levels);
            if (levels != null)
            {
                changed.Add(new ShelfPlacement { ShelfId = shelfId, Levels = levels });
            }
        }
        return changed;
    }

    // Each value is a variant's ID and a level, separated by "|". Values that do not read that
    // way are ignored.
    private static Dictionary<string, HashSet<int>> ReadSelection(List<string> selected)
    {
        Dictionary<string, HashSet<int>> levelsByVariant = new Dictionary<string, HashSet<int>>();
        foreach (string value in selected)
        {
            string[] parts = value.Split('|');
            if (parts.Length != 2 || parts[0] == "" || !int.TryParse(parts[1], out int level))
            {
                continue;
            }
            if (!levelsByVariant.ContainsKey(parts[0]))
            {
                levelsByVariant[parts[0]] = new HashSet<int>();
            }
            levelsByVariant[parts[0]].Add(level);
        }
        return levelsByVariant;
    }

    private static List<ShelfAppearance> ToAppearances(StoreVariant variant, string shelfId)
    {
        List<int> levels = ShelfPlacement.MergeByShelf(variant.Shelves).Single((ShelfPlacement placement) => placement.ShelfId == shelfId).Levels;
        if (levels.Count == 0)
        {
            return new List<ShelfAppearance> { new ShelfAppearance { Variant = variant, Level = 0 } };
        }
        return levels.Select((int level) => new ShelfAppearance { Variant = variant, Level = level }).ToList();
    }

    // This is the shelf's last audit as text, such as "Last audited 4 hours ago by josh".
    private string DescribeLastAudit(Shelf shelf)
    {
        return shelf.LastAuditedAt == null ? "Never audited" : $"Last audited {DescribeAge(_clock.GetUtcNow() - shelf.LastAuditedAt.Value)} by {shelf.LastAuditedBy?.UserName ?? "a deleted account"}";
    }

    // Each run of digits is padded with zeros to the longest a name can hold, so names compare
    // by their numbers' values.
    private static string NaturalSortKey(string name)
    {
        return Regex.Replace(name, "[0-9]+", (Match digits) => digits.Value.PadLeft(MaxShelfNameLength, '0'));
    }

    // This says how long ago something happened in the largest whole unit that fits, such as
    // "4 hours ago", or "just now" within a minute.
    private static string DescribeAge(TimeSpan age)
    {
        if (age.TotalMinutes < 1)
        {
            return "just now";
        }
        (int count, string unit) = age.TotalHours < 1 ? ((int)age.TotalMinutes, "minute") : age.TotalDays < 1 ? ((int)age.TotalHours, "hour") : ((int)age.TotalDays, "day");
        return $"{count} {unit}{(count == 1 ? "" : "s")} ago";
    }

    // The message is kept for the next page, which the change redirects to.
    private void KeepProblem(ShelfChangeResult result, int variantCount)
    {
        if (result.Error != null)
        {
            TempData[ProblemKey] = $"{result.NotWrittenVariantIds.Count} of {variantCount} variants were not changed. {result.Error}";
        }
        else if (result.MissingVariantIds.Count > 0)
        {
            TempData[ProblemKey] = variantCount == 1 ? "That variant no longer exists in the store." : $"{result.MissingVariantIds.Count} of {variantCount} variants no longer exist in the store.";
        }
    }
}
