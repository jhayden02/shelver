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

namespace Shelver.Controllers;

[Authorize(Roles = Roles.Administrator)]
public class BuildingsController : Controller
{
    private readonly ShelverDbContext _database;

    public BuildingsController(ShelverDbContext database)
    {
        _database = database;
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
        // Every floor starts with floor 1's size and no offset.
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

        // Validation guarantees the numbers are present, so the null-forgiving reads are safe.
        // The new size is checked on a copy, so a refused change leaves the drawn floor as saved.
        Floor resized = new Floor { Number = floor, WidthMm = LengthUnits.FeetToMillimeters(floorForm.WidthFeet!.Value), HeightMm = LengthUnits.FeetToMillimeters(floorForm.HeightFeet!.Value), OffsetXMm = LengthUnits.FeetToMillimeters(floorForm.OffsetXFeet!.Value), OffsetYMm = LengthUnits.FeetToMillimeters(floorForm.OffsetYFeet!.Value) };
        if (editor.Floor.Walls.Any((Wall wall) => !resized.Contains(wall.StartX, wall.StartY) || !resized.Contains(wall.EndX, wall.EndY)))
        {
            ModelState.AddModelError("", $"Some walls would be outside floor {floor}. Move them first.");
            editor.FloorForm = floorForm;
            return View(nameof(Edit), editor);
        }
        editor.Floor.WidthMm = resized.WidthMm;
        editor.Floor.HeightMm = resized.HeightMm;
        editor.Floor.OffsetXMm = resized.OffsetXMm;
        editor.Floor.OffsetYMm = resized.OffsetYMm;
        await _database.SaveChangesAsync();

        return RedirectToAction(nameof(Edit), new { id, floor });
    }

    // The new wall runs across the middle half of the floor, so it is always inside it.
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
        int y = selectedFloor.OffsetYMm + selectedFloor.HeightMm / 2;
        selectedFloor.Walls.Add(new Wall { StartX = selectedFloor.OffsetXMm + selectedFloor.WidthMm / 4, StartY = y, EndX = selectedFloor.OffsetXMm + selectedFloor.WidthMm * 3 / 4, EndY = y });
        await _database.SaveChangesAsync();

        return RedirectToAction(nameof(Edit), new { id, floor });
    }

    // The editor's script calls this when a drag ends. A refusal returns the reason as text, and
    // the script puts the wall back where it was.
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
        string? problem = wall.FindProblem(editor.Floor);
        if (problem != null)
        {
            return BadRequest(problem);
        }
        await _database.SaveChangesAsync();

        return NoContent();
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

        return RedirectToAction(nameof(Edit), new { id, floor });
    }

    // This returns null when the building or the floor does not exist, which every action
    // answers with Not Found.
    private async Task<BuildingEditorViewModel?> LoadEditorAsync(int id, int floorNumber)
    {
        Building? building = await _database.Buildings
            .Include((Building candidate) => candidate.Floors.OrderBy((Floor floor) => floor.Number))
            .ThenInclude((Floor floor) => floor.Walls)
            .ThenInclude((Wall wall) => wall.Doors)
            .SingleOrDefaultAsync((Building candidate) => candidate.Id == id);
        Floor? selectedFloor = building?.Floors.SingleOrDefault((Floor floor) => floor.Number == floorNumber);
        if (building == null || selectedFloor == null)
        {
            return null;
        }
        return new BuildingEditorViewModel { Building = building, Floor = selectedFloor };
    }
}
