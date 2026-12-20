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
        Floor resized = new Floor { Number = floor, WidthMm = LengthUnits.FeetToMillimeters(floorForm.WidthFeet!.Value), HeightMm = LengthUnits.FeetToMillimeters(floorForm.HeightFeet!.Value) };
        if (editor.Floor.Walls.Any((Wall wall) => !resized.Contains(wall.StartX, wall.StartY) || !resized.Contains(wall.EndX, wall.EndY)))
        {
            ModelState.AddModelError("", $"Some walls would be outside floor {floor}. Move them first.");
            editor.FloorForm = floorForm;
            return View(nameof(Edit), editor);
        }
        editor.Floor.WidthMm = resized.WidthMm;
        editor.Floor.HeightMm = resized.HeightMm;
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
        int y = selectedFloor.HeightMm / 2;
        selectedFloor.Walls.Add(new Wall { StartX = selectedFloor.WidthMm / 4, StartY = y, EndX = selectedFloor.WidthMm * 3 / 4, EndY = y });
        await _database.SaveChangesAsync();

        return RedirectToAction(nameof(Edit), new { id, floor });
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
        return await SaveIfAllowedAsync(wall, editor.Floor);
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
        return await SaveIfAllowedAsync(wall, editor.Floor);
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
        return await SaveIfAllowedAsync(wall, editor.Floor);
    }

    // The change is "swing" to flip the side the door opens toward, "hinge" to move a single
    // door's hinge to the other edge, or "kind" to switch between single and double.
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
        Door changed = wall.Doors.Single((Door door) => door.Id == doorId);
        switch (change)
        {
            case "swing":
                changed.SwingSide = changed.SwingSide == DoorSwingSide.Left ? DoorSwingSide.Right : DoorSwingSide.Left;
                break;
            case "hinge":
                changed.HingeEnd = changed.HingeEnd == DoorHingeEnd.Start ? DoorHingeEnd.End : DoorHingeEnd.Start;
                break;
            case "kind":
                changed.Kind = changed.Kind == DoorKind.Single ? DoorKind.Double : DoorKind.Single;
                break;
            default:
                return BadRequest($"\"{change}\" is not a door change.");
        }
        return await SaveIfAllowedAsync(wall, editor.Floor);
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

    // The editor's script shows a refusal's reason and puts things back as they were. Nothing
    // is saved unless the wall and its doors break no rule.
    private async Task<IActionResult> SaveIfAllowedAsync(Wall wall, Floor floor)
    {
        string? problem = wall.FindProblem(floor);
        if (problem != null)
        {
            return BadRequest(problem);
        }
        await _database.SaveChangesAsync();
        return NoContent();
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
