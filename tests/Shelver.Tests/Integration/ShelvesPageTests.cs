/***********************************************************************************************
*
*   ShelvesPageTests.cs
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



using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shelver.Data;
using Shelver.Models;

namespace Shelver.Tests.Integration;

public class ShelvesPageTests
{
    [Fact]
    public async Task GetShelves_NoSortGiven_ListsNeverAuditedFirstThenOldestAudit()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        await SaveShelvesAsync(factory, "Warehouse", "B10", "B6", "a2", "C1");
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);
        await SetAuditAsync(factory, "B6", TimeSpan.FromDays(1));
        await SetAuditAsync(factory, "C1", TimeSpan.FromDays(3));

        string page = await client.GetStringAsync("/Shelves");

        AssertInOrder(page, ">a2<", ">B10<", ">C1<", ">B6<");
        Assert.Contains("Last audited 3 days ago by auditor", page);
        Assert.Contains("Never audited", page);
    }

    [Fact]
    public async Task GetShelves_SortedByName_UsesNaturalOrderIgnoringCase()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        await SaveShelvesAsync(factory, "Warehouse", "B10", "B6", "a2", "C1");
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);
        await SetAuditAsync(factory, "B10", TimeSpan.FromDays(1));

        string page = await client.GetStringAsync("/Shelves?sort=name");

        AssertInOrder(page, ">a2<", ">B6<", ">B10<", ">C1<");
    }

    [Fact]
    public async Task GetShelves_EachRowShowsItsPlaceAndOpensItsView()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        await SaveShelvesAsync(factory, "Warehouse", "B6");
        await SaveShelvesAsync(factory, "Office", "O1", "O2");
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);
        int o2Id = await FindShelfIdAsync(factory, "O2");

        string page = await client.GetStringAsync("/Shelves");

        Assert.Contains("Warehouse, floor 1", page);
        Assert.Contains("Office, floor 2", page);
        Assert.Contains($"href=\"/Shelves/{o2Id}\"", page);
    }

    [Fact]
    public async Task GetShelves_NoShelves_SaysSo()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync("/Shelves");

        Assert.Contains("No shelves yet.", page);
        Assert.Contains(">Shelves</a>", page);
    }

    private static void AssertInOrder(string page, params string[] texts)
    {
        List<int> positions = texts.Select((string text) => page.IndexOf(text, StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, positions);
        Assert.Equal(positions.Order().ToList(), positions);
    }

    // This saves a building with one floor for each shelf name, and that shelf on it, named in
    // floor order.
    private static async Task SaveShelvesAsync(ShelverWebApplicationFactory factory, string buildingName, params string[] shelfNamesByFloor)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ShelverDbContext database = scope.ServiceProvider.GetRequiredService<ShelverDbContext>();
        database.Buildings.Add(new Building { Name = buildingName, Floors = shelfNamesByFloor.Select((string shelfName, int index) => new Floor { Number = index + 1, WidthMm = 10000, HeightMm = 10000, Shelves = new List<Shelf> { new Shelf { Name = shelfName, WidthMm = 1219, DepthMm = 610, LevelCount = 5 } } }).ToList() });
        await database.SaveChangesAsync();
    }

    // The audit is set in the database, because moving the clock that far would sign the
    // client out.
    private static async Task SetAuditAsync(ShelverWebApplicationFactory factory, string shelfName, TimeSpan age)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ShelverDbContext database = scope.ServiceProvider.GetRequiredService<ShelverDbContext>();
        Shelf shelf = await database.Shelves.SingleAsync((Shelf candidate) => candidate.Name == shelfName);
        shelf.LastAuditedAt = factory.Clock.GetUtcNow() - age;
        shelf.LastAuditedByUserId = (await database.Users.SingleAsync((ShelverUser user) => user.UserName == "auditor")).Id;
        await database.SaveChangesAsync();
    }

    private static async Task<int> FindShelfIdAsync(ShelverWebApplicationFactory factory, string shelfName)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ShelverDbContext database = scope.ServiceProvider.GetRequiredService<ShelverDbContext>();
        return (await database.Shelves.SingleAsync((Shelf candidate) => candidate.Name == shelfName)).Id;
    }
}
