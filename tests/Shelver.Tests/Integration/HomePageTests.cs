/***********************************************************************************************
*
*   HomePageTests.cs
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


using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shelver.Data;
using Shelver.Models;

namespace Shelver.Tests.Integration;

public class HomePageTests
{
    [Fact]
    public async Task GetHome_NoBuildings_SaysSo()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync("/");

        Assert.Contains("No buildings yet. An Administrator creates them.", page);
    }

    [Fact]
    public async Task GetHome_NoBuildingGiven_ShowsFloor1OfFirstBuildingByName()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        await SaveBuildingAsync(factory, "Warehouse", "A1", "A2");
        await SaveBuildingAsync(factory, "Office", "O1", "O2");
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync("/");

        Assert.Contains(">O1</text>", page);
        Assert.DoesNotContain(">O2</text>", page);
        Assert.DoesNotContain(">A1</text>", page);
    }

    [Fact]
    public async Task GetHome_BuildingAndFloorGiven_ShowsThatFloor()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        await SaveBuildingAsync(factory, "Office", "O1", "O2");
        int warehouseId = await SaveBuildingAsync(factory, "Warehouse", "A1", "A2");
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync($"/?building={warehouseId}&floor=2");

        Assert.Contains(">A2</text>", page);
        Assert.DoesNotContain(">A1</text>", page);
    }

    [Fact]
    public async Task GetHome_OneFloor_ShowsNoFloorLinks()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        await SaveBuildingAsync(factory, "Office", "O1");
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync("/");

        Assert.Contains(">O1</text>", page);
        Assert.DoesNotContain(">Floor 1</a>", page);
    }

    [Fact]
    public async Task GetHome_TwoFloors_ShowsFloorLinks()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        await SaveBuildingAsync(factory, "Office", "O1", "O2");
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync("/");

        Assert.Contains(">Floor 2</a>", page);
    }

    [Fact]
    public async Task GetHome_FloorDoesNotExist_IsNotFound()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        int buildingId = await SaveBuildingAsync(factory, "Office", "O1", "O2");
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        HttpResponseMessage response = await client.GetAsync($"/?building={buildingId}&floor=3");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetHome_ShelfGiven_HighlightsOnlyThatShelfAndLinksDropIt()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        int buildingId = await SaveBuildingAsync(factory, "Office", "O1", "O2");
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);
        int o1Id;
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            o1Id = await scope.ServiceProvider.GetRequiredService<ShelverDbContext>().Shelves.Where((Shelf shelf) => shelf.Name == "O1").Select((Shelf shelf) => shelf.Id).SingleAsync();
        }

        string page = await client.GetStringAsync($"/?building={buildingId}&floor=1&shelf={o1Id}");

        Assert.Contains($"class=\"shelf highlighted\" data-shelf-id=\"{o1Id}\"", page);
        Assert.Single(page.Split("shelf highlighted").Skip(1));
        Assert.DoesNotContain("shelf=", page);
    }

    // This saves a building with one floor for each shelf name, and that shelf on it, named in
    // floor order.
    private static async Task<int> SaveBuildingAsync(ShelverWebApplicationFactory factory, string name, params string[] shelfNamesByFloor)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ShelverDbContext database = scope.ServiceProvider.GetRequiredService<ShelverDbContext>();
        Building building = new Building { Name = name, Floors = shelfNamesByFloor.Select((string shelfName, int index) => CreateFloor(index + 1, shelfName)).ToList() };
        database.Buildings.Add(building);
        await database.SaveChangesAsync();
        return building.Id;
    }

    private static Floor CreateFloor(int number, string shelfName)
    {
        return new Floor { Number = number, WidthMm = 10000, HeightMm = 10000, Shelves = new List<Shelf> { new Shelf { Name = shelfName, WidthMm = 1219, DepthMm = 610, LevelCount = 5 } } };
    }
}
