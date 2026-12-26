/***********************************************************************************************
*
*   HomeController.cs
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

using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Shelver.Data;
using Shelver.Models;

namespace Shelver.Controllers;

public class HomeController : Controller
{
    private readonly ShelverDbContext _database;

    public HomeController(ShelverDbContext database)
    {
        _database = database;
    }

    // With no building given, this shows the first building by name. With no floor given, it
    // shows floor 1. A building or floor that does not exist is not found. A shelf given is
    // highlighted; the building and floor links leave it out, so changing either clears it.
    public async Task<IActionResult> Index(int? building, int floor = 1, int? shelf = null)
    {
        List<Building> buildings = await _database.Buildings.OrderBy((Building candidate) => candidate.Name).ToListAsync();
        if (buildings.Count == 0)
        {
            return View(new HomeViewModel());
        }
        int buildingId = building ?? buildings[0].Id;
        Building? selectedBuilding = await _database.Buildings
            .Include((Building candidate) => candidate.Floors.OrderBy((Floor candidateFloor) => candidateFloor.Number))
            .ThenInclude((Floor candidateFloor) => candidateFloor.Walls)
            .ThenInclude((Wall wall) => wall.Doors)
            .Include((Building candidate) => candidate.Floors)
            .ThenInclude((Floor candidateFloor) => candidateFloor.Shelves)
            .SingleOrDefaultAsync((Building candidate) => candidate.Id == buildingId);
        Floor? selectedFloor = selectedBuilding?.Floors.SingleOrDefault((Floor candidateFloor) => candidateFloor.Number == floor);
        if (selectedBuilding == null || selectedFloor == null)
        {
            return NotFound();
        }
        return View(new HomeViewModel { Buildings = buildings, Building = selectedBuilding, Floor = selectedFloor, HighlightedShelfId = shelf });
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
