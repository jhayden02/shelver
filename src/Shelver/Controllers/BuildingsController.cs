/***********************************************************************************************
*
*   BuildingsController.cs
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

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shelver.Data;
using Shelver.Models;
using Shelver.Store;

namespace Shelver.Controllers;

[Authorize(Roles = Roles.Administrator)]
public class BuildingsController : Controller
{
    private readonly ShelverDbContext _database;
    private readonly IStore _store;
    private readonly VariantShelfWriter _writer;
    private readonly VariantCatalog _catalog;

    public BuildingsController(ShelverDbContext database, IStore store, VariantShelfWriter writer, VariantCatalog catalog)
    {
        _database = database;
        _store = store;
        _writer = writer;
        _catalog = catalog;
    }

    public async Task<IActionResult> Index()
    {
        List<Building> buildings = await _database.Buildings.Include((Building building) => building.Floors).OrderBy((Building building) => building.Name).ToListAsync();
        return View(buildings);
    }

    public IActionResult Create()
    {
        return View(new CreateBuildingViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateBuildingViewModel form)
    {
        if (!ModelState.IsValid)
        {
            return View(form);
        }

        // Validation guarantees the numbers are present, so the null-forgiving reads are safe.
        // Every floor starts with floor 1's size.
        Building building = new Building { Name = form.Name.Trim() };
        for (int number = 1; number <= form.FloorCount!.Value; number++)
        {
            building.Floors.Add(new Floor { Number = number, WidthMm = LengthUnits.FeetToMillimeters(form.WidthFeet!.Value), HeightMm = LengthUnits.FeetToMillimeters(form.HeightFeet!.Value) });
        }
        _database.Buildings.Add(building);
        await _database.SaveChangesAsync();

        return RedirectToAction(nameof(Edit), new { id = building.Id });
    }

    public async Task<IActionResult> Edit(int id, int floor = 1)
    {
        BuildingEditorViewModel? editor = await LoadEditorAsync(id, floor);
        if (editor == null)
        {
            return NotFound();
        }
        editor.FloorForm = EditFloorViewModel.FromFloor(editor.Floor);
        return View(editor);
    }

    // A refused name shows the editor again with the name as typed.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Rename(int id, int floor, RenameBuildingViewModel renameForm)
    {
        BuildingEditorViewModel? editor = await LoadEditorAsync(id, floor);
        if (editor == null)
        {
            return NotFound();
        }
        if (!ModelState.IsValid)
        {
            editor.FloorForm = EditFloorViewModel.FromFloor(editor.Floor);
            editor.RenameForm = renameForm;
            return View(nameof(Edit), editor);
        }
        editor.Building.Name = renameForm.Name.Trim();
        await _database.SaveChangesAsync();

        return RedirectToAction(nameof(Edit), new { id, floor });
    }

    public async Task<IActionResult> Delete(int id)
    {
        DeleteBuildingViewModel? confirmation = await LoadDeleteConfirmationAsync(id);
        if (confirmation == null)
        {
            return NotFound();
        }
        return View(confirmation);
    }

    // The building is deleted only when the typed name matches its name, ignoring case and
    // surrounding spaces. Its shelves are deleted one at a time by the shelf rules. The first
    // failure stops the rest and keeps the building, so deleting again finishes the job. Its
    // floors, walls, and doors are deleted with it.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, string? typedName)
    {
        Building? building = await _database.Buildings
            .Include((Building candidate) => candidate.Floors)
            .ThenInclude((Floor floor) => floor.Shelves)
            .SingleOrDefaultAsync((Building candidate) => candidate.Id == id);
        if (building == null)
        {
            return NotFound();
        }
        if (!string.Equals((typedName ?? "").Trim(), building.Name, StringComparison.OrdinalIgnoreCase))
        {
            return await ShowDeleteProblemAsync(id, typedName, "The name typed does not match the building's name.");
        }

        List<Shelf> shelves = building.Floors.SelectMany((Floor floor) => floor.Shelves).ToList();
        int deletedCount = 0;
        foreach (Shelf shelf in shelves)
        {
            string? problem = await DeleteShelfEverywhereAsync(shelf);
            if (problem != null)
            {
                return await ShowDeleteProblemAsync(id, typedName, $"Shelf {shelf.Name} was not deleted, because {problem} {deletedCount} of {shelves.Count} shelves were deleted, and the building was kept. Delete it again to finish.");
            }
            deletedCount++;
        }
        _database.Buildings.Remove(building);
        await _database.SaveChangesAsync();

        return RedirectToAction(nameof(Index));
    }

    // The form's fields are named FloorForm.WidthFeet and so on because the editor page binds
    // them through its FloorForm property. The parameter name supplies that same prefix.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditFloor(int id, int floor, EditFloorViewModel floorForm)
    {
        BuildingEditorViewModel? editor = await LoadEditorAsync(id, floor);
        if (editor == null)
        {
            return NotFound();
        }
        if (!ModelState.IsValid)
        {
            editor.FloorForm = floorForm;
            return View(nameof(Edit), editor);
        }

        // Validation guarantees the numbers are present, so the null-forgiving reads are safe. A
        // refused size is put back, so the page draws the floor as saved.
        int savedWidthMm = editor.Floor.WidthMm;
        int savedHeightMm = editor.Floor.HeightMm;
        editor.Floor.WidthMm = LengthUnits.FeetToMillimeters(floorForm.WidthFeet!.Value);
        editor.Floor.HeightMm = LengthUnits.FeetToMillimeters(floorForm.HeightFeet!.Value);
        string? problem = editor.Floor.FindProblem();
        if (problem != null)
        {
            editor.Floor.WidthMm = savedWidthMm;
            editor.Floor.HeightMm = savedHeightMm;
            ModelState.AddModelError("", problem);
            editor.FloorForm = floorForm;
            return View(nameof(Edit), editor);
        }
        await _database.SaveChangesAsync();

        return RedirectToAction(nameof(Edit), new { id, floor });
    }

    // The new wall runs across the middle half of the floor, so it is always inside it. The
    // editor's script calls this and selects the wall by the ID returned.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddWall(int id, int floor)
    {
        BuildingEditorViewModel? editor = await LoadEditorAsync(id, floor);
        if (editor == null)
        {
            return NotFound();
        }
        Floor selectedFloor = editor.Floor;
        int y = selectedFloor.HeightMm / 2;
        Wall wall = new Wall { StartX = selectedFloor.WidthMm / 4, StartY = y, EndX = selectedFloor.WidthMm * 3 / 4, EndY = y };
        selectedFloor.Walls.Add(wall);
        await _database.SaveChangesAsync();

        return Ok(wall.Id);
    }

    // The editor's script calls this when a wall's drag ends.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveWall(int id, int floor, int wallId, int startX, int startY, int endX, int endY)
    {
        BuildingEditorViewModel? editor = await LoadEditorAsync(id, floor);
        Wall? wall = editor?.Floor.Walls.SingleOrDefault((Wall candidate) => candidate.Id == wallId);
        if (editor == null || wall == null)
        {
            return NotFound();
        }
        wall.StartX = startX;
        wall.StartY = startY;
        wall.EndX = endX;
        wall.EndY = endY;
        return await SaveIfAllowedAsync(editor.Floor);
    }

    // The database deletes the wall's doors with it.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteWall(int id, int floor, int wallId)
    {
        BuildingEditorViewModel? editor = await LoadEditorAsync(id, floor);
        Wall? wall = editor?.Floor.Walls.SingleOrDefault((Wall candidate) => candidate.Id == wallId);
        if (editor == null || wall == null)
        {
            return NotFound();
        }
        _database.Walls.Remove(wall);
        await _database.SaveChangesAsync();

        return NoContent();
    }

    // A new door is a single door at the middle of its wall, refused when it does not fit there.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddDoor(int id, int floor, int wallId)
    {
        BuildingEditorViewModel? editor = await LoadEditorAsync(id, floor);
        Wall? wall = editor?.Floor.Walls.SingleOrDefault((Wall candidate) => candidate.Id == wallId);
        if (editor == null || wall == null)
        {
            return NotFound();
        }
        wall.Doors.Add(new Door { OffsetMm = wall.LengthMm / 2 });
        return await SaveIfAllowedAsync(editor.Floor);
    }

    // The editor's script calls this when a door's drag ends.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveDoor(int id, int floor, int doorId, int offsetMm)
    {
        BuildingEditorViewModel? editor = await LoadEditorAsync(id, floor);
        Wall? wall = editor?.Floor.Walls.SingleOrDefault((Wall candidate) => candidate.Doors.Any((Door door) => door.Id == doorId));
        if (editor == null || wall == null)
        {
            return NotFound();
        }
        wall.Doors.Single((Door door) => door.Id == doorId).OffsetMm = offsetMm;
        return await SaveIfAllowedAsync(editor.Floor);
    }

    // The only change is "kind", which switches the door between single and double.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeDoor(int id, int floor, int doorId, string change)
    {
        BuildingEditorViewModel? editor = await LoadEditorAsync(id, floor);
        Wall? wall = editor?.Floor.Walls.SingleOrDefault((Wall candidate) => candidate.Doors.Any((Door door) => door.Id == doorId));
        if (editor == null || wall == null)
        {
            return NotFound();
        }
        if (change != "kind")
        {
            return BadRequest($"\"{change}\" is not a door change.");
        }
        Door changed = wall.Doors.Single((Door door) => door.Id == doorId);
        changed.Kind = changed.Kind == DoorKind.Single ? DoorKind.Double : DoorKind.Single;
        return await SaveIfAllowedAsync(editor.Floor);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteDoor(int id, int floor, int doorId)
    {
        BuildingEditorViewModel? editor = await LoadEditorAsync(id, floor);
        Door? door = editor?.Floor.Walls.SelectMany((Wall wall) => wall.Doors).SingleOrDefault((Door candidate) => candidate.Id == doorId);
        if (editor == null || door == null)
        {
            return NotFound();
        }
        _database.Doors.Remove(door);
        await _database.SaveChangesAsync();

        return NoContent();
    }

    // A new shelf is placed in the middle of the floor. Its store entry is created first, so the
    // shelf is saved only with an entry, and the entry is deleted again if the save fails.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddShelf(int id, int floor, ShelfFormViewModel shelfForm)
    {
        BuildingEditorViewModel? editor = await LoadEditorAsync(id, floor);
        if (editor == null)
        {
            return NotFound();
        }
        if (!ModelState.IsValid)
        {
            return BadRequest(FirstFormError());
        }
        Shelf shelf = new Shelf();
        ApplyShelfForm(shelf, shelfForm);
        shelf.LeftMm = (editor.Floor.WidthMm - shelf.WidthMm) / 2;
        shelf.TopMm = (editor.Floor.HeightMm - shelf.DepthMm) / 2;
        editor.Floor.Shelves.Add(shelf);
        string? problem = await FindNameProblemAsync(shelf) ?? editor.Floor.FindProblem();
        if (problem != null)
        {
            return BadRequest(problem);
        }

        try
        {
            shelf.StoreEntryId = await _store.CreateShelfAsync(new ShelfEntry { Name = shelf.Name, LevelCount = shelf.LevelCount });
        }
        catch (Exception exception) when (StoreFailure.Is(exception))
        {
            return StoreRefused(exception);
        }
        try
        {
            await _database.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            await _store.DeleteShelfAsync(shelf.StoreEntryId);
            throw;
        }

        return Ok(shelf.Id);
    }

    // The editor's script calls this when a shelf's drag ends.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveShelf(int id, int floor, int shelfId, int leftMm, int topMm)
    {
        BuildingEditorViewModel? editor = await LoadEditorAsync(id, floor);
        Shelf? shelf = editor?.Floor.Shelves.SingleOrDefault((Shelf candidate) => candidate.Id == shelfId);
        if (editor == null || shelf == null)
        {
            return NotFound();
        }
        shelf.LeftMm = leftMm;
        shelf.TopMm = topMm;
        return await SaveIfAllowedAsync(editor.Floor);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RotateShelf(int id, int floor, int shelfId)
    {
        BuildingEditorViewModel? editor = await LoadEditorAsync(id, floor);
        Shelf? shelf = editor?.Floor.Shelves.SingleOrDefault((Shelf candidate) => candidate.Id == shelfId);
        if (editor == null || shelf == null)
        {
            return NotFound();
        }
        shelf.Rotate();
        return await SaveIfAllowedAsync(editor.Floor);
    }

    // A new size keeps the shelf's top-left corner. A new name or level count is written to
    // the shelf's store entry first, and nothing is saved if the store refuses it. After the
    // save, every variant on the shelf is rewritten so its printable location shows the name,
    // and variants on levels above the level count are moved to unplaced. This runs on every
    // save, so saving again retries variants a failed rewrite missed.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditShelf(int id, int floor, int shelfId, ShelfFormViewModel shelfForm)
    {
        BuildingEditorViewModel? editor = await LoadEditorAsync(id, floor);
        Shelf? shelf = editor?.Floor.Shelves.SingleOrDefault((Shelf candidate) => candidate.Id == shelfId);
        if (editor == null || shelf == null)
        {
            return NotFound();
        }
        if (!ModelState.IsValid)
        {
            return BadRequest(FirstFormError());
        }
        string savedName = shelf.Name;
        int savedLevelCount = shelf.LevelCount;
        ApplyShelfForm(shelf, shelfForm);
        string? problem = await FindNameProblemAsync(shelf) ?? editor.Floor.FindProblem();
        if (problem != null)
        {
            return BadRequest(problem);
        }

        if (shelf.Name != savedName || shelf.LevelCount != savedLevelCount)
        {
            try
            {
                await _store.UpdateShelvesAsync(new List<ShelfEntry> { new ShelfEntry { Id = shelf.StoreEntryId, Name = shelf.Name, LevelCount = shelf.LevelCount } });
            }
            catch (Exception exception) when (StoreFailure.Is(exception))
            {
                return StoreRefused(exception);
            }
        }
        await _database.SaveChangesAsync();

        string? rewriteProblem = await ChangeVariantsOnShelfAsync(shelf, (StoreVariant variant) => variant.Shelves.Select((ShelfPlacement placement) => placement.ShelfId != shelf.StoreEntryId ? placement : new ShelfPlacement { ShelfId = placement.ShelfId, Levels = placement.Levels.Where((int level) => level <= shelf.LevelCount).ToList() }).ToList());
        if (rewriteProblem != null)
        {
            return StatusCode(StatusCodes.Status502BadGateway, $"The shelf was saved, but {rewriteProblem} Save the shelf again to retry.");
        }
        return NoContent();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteShelf(int id, int floor, int shelfId)
    {
        BuildingEditorViewModel? editor = await LoadEditorAsync(id, floor);
        Shelf? shelf = editor?.Floor.Shelves.SingleOrDefault((Shelf candidate) => candidate.Id == shelfId);
        if (editor == null || shelf == null)
        {
            return NotFound();
        }
        string? problem = await DeleteShelfEverywhereAsync(shelf);
        if (problem != null)
        {
            return StatusCode(StatusCodes.Status502BadGateway, $"The shelf was not deleted, because {problem} Delete it again to retry.");
        }
        return NoContent();
    }

    // The shelf is taken off every variant first, which also rewrites their printable
    // locations, then its store entry and row are deleted. This returns null, or a phrase
    // saying why the shelf was not deleted. A failure leaves the shelf in place, and deleting
    // again finishes the job.
    private async Task<string?> DeleteShelfEverywhereAsync(Shelf shelf)
    {
        string? removeProblem = await ChangeVariantsOnShelfAsync(shelf, (StoreVariant variant) => variant.Shelves.Where((ShelfPlacement placement) => placement.ShelfId != shelf.StoreEntryId).ToList());
        if (removeProblem != null)
        {
            return removeProblem;
        }
        try
        {
            await _store.DeleteShelfAsync(shelf.StoreEntryId);
        }
        catch (Exception exception) when (StoreFailure.Is(exception))
        {
            return $"the store did not delete its entry. {exception.Message}";
        }
        _database.Shelves.Remove(shelf);
        await _database.SaveChangesAsync();
        return null;
    }

    // This applies the change to every variant on the shelf and returns null, or a phrase
    // saying how many variants were not written and why.
    private async Task<string?> ChangeVariantsOnShelfAsync(Shelf shelf, Func<StoreVariant, List<ShelfPlacement>> change)
    {
        List<StoreVariant> variants;
        try
        {
            variants = await _store.GetVariantsOnShelfAsync(shelf.StoreEntryId);
        }
        catch (Exception exception) when (StoreFailure.Is(exception))
        {
            return $"its variants could not be read. {exception.Message}";
        }
        ShelfChangeResult result = await _writer.ChangeShelvesAsync(variants.Select((StoreVariant variant) => variant.Id).ToList(), change);
        if (result.Error == null)
        {
            return null;
        }
        return $"{result.NotWrittenVariantIds.Count} of its {variants.Count} variants were not written. {result.Error}";
    }

    // Validation guarantees the numbers are present, so the null-forgiving reads are safe.
    private static void ApplyShelfForm(Shelf shelf, ShelfFormViewModel shelfForm)
    {
        shelf.Name = shelfForm.Name.Trim();
        shelf.WidthMm = LengthUnits.FeetToMillimeters(shelfForm.WidthFeet!.Value);
        shelf.DepthMm = LengthUnits.FeetToMillimeters(shelfForm.DepthFeet!.Value);
        shelf.LevelCount = shelfForm.LevelCount!.Value;
    }

    // Names are compared by the database, which ignores case for shelf names.
    private async Task<string?> FindNameProblemAsync(Shelf shelf)
    {
        bool isTaken = await _database.Shelves.AnyAsync((Shelf other) => other.Id != shelf.Id && other.Name == shelf.Name);
        return isTaken ? $"Another shelf is already named {shelf.Name}." : null;
    }

    private string FirstFormError()
    {
        return ModelState.Values.SelectMany((Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateEntry entry) => entry.Errors).First().ErrorMessage;
    }

    private ObjectResult StoreRefused(Exception exception)
    {
        return StatusCode(StatusCodes.Status502BadGateway, $"The store did not save the change, so nothing was changed. {exception.Message}");
    }

    // The editor's script shows a refusal's reason and puts things back as they were. Nothing
    // is saved unless everything on the floor breaks no rule.
    private async Task<IActionResult> SaveIfAllowedAsync(Floor floor)
    {
        string? problem = floor.FindProblem();
        if (problem != null)
        {
            return BadRequest(problem);
        }
        await _database.SaveChangesAsync();
        return NoContent();
    }

    // The variant count comes from the copy of the catalog, and is null when it cannot be read.
    // This returns null when the building does not exist.
    private async Task<DeleteBuildingViewModel?> LoadDeleteConfirmationAsync(int id)
    {
        Building? building = await _database.Buildings
            .Include((Building candidate) => candidate.Floors)
            .ThenInclude((Floor floor) => floor.Shelves)
            .SingleOrDefaultAsync((Building candidate) => candidate.Id == id);
        if (building == null)
        {
            return null;
        }
        HashSet<string> entryIds = building.Floors.SelectMany((Floor floor) => floor.Shelves).Select((Shelf shelf) => shelf.StoreEntryId).ToHashSet();
        int? variantCount = null;
        try
        {
            List<StoreVariant> variants = await _catalog.SearchAsync("");
            variantCount = variants.Count((StoreVariant variant) => variant.Shelves.Any((ShelfPlacement placement) => entryIds.Contains(placement.ShelfId)));
        }
        catch (Exception exception) when (StoreFailure.Is(exception))
        {
            // The page then says the variants could not be counted.
        }
        return new DeleteBuildingViewModel { BuildingId = building.Id, BuildingName = building.Name, ShelfCount = entryIds.Count, VariantCount = variantCount };
    }

    private async Task<IActionResult> ShowDeleteProblemAsync(int id, string? typedName, string problem)
    {
        DeleteBuildingViewModel? confirmation = await LoadDeleteConfirmationAsync(id);
        if (confirmation == null)
        {
            return NotFound();
        }
        confirmation.TypedName = typedName ?? "";
        confirmation.Problem = problem;
        return View(nameof(Delete), confirmation);
    }

    // This returns null when the building or the floor does not exist, which every action
    // answers with Not Found.
    private async Task<BuildingEditorViewModel?> LoadEditorAsync(int id, int floorNumber)
    {
        Building? building = await _database.Buildings
            .Include((Building candidate) => candidate.Floors.OrderBy((Floor floor) => floor.Number))
            .ThenInclude((Floor floor) => floor.Walls)
            .ThenInclude((Wall wall) => wall.Doors)
            .Include((Building candidate) => candidate.Floors)
            .ThenInclude((Floor floor) => floor.Shelves)
            .SingleOrDefaultAsync((Building candidate) => candidate.Id == id);
        Floor? selectedFloor = building?.Floors.SingleOrDefault((Floor floor) => floor.Number == floorNumber);
        if (building == null || selectedFloor == null)
        {
            return null;
        }
        return new BuildingEditorViewModel { Building = building, Floor = selectedFloor, RenameForm = new RenameBuildingViewModel { Name = building.Name } };
    }
}
