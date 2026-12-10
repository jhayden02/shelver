/***********************************************************************************************
*
*   BuildingsPageTests.cs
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
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shelver.Data;
using Shelver.Models;

namespace Shelver.Tests.Integration;

// Each test starts the whole app with its own empty database, so tests never see each
// other's buildings.
public class BuildingsPageTests
{
    [Fact]
    public async Task GetIndex_NoBuildings_ShowsOnlyCreateButton()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);

        HttpResponseMessage response = await client.GetAsync("/Buildings");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("building-empty", body);
        Assert.Contains("Create building", body);
        Assert.DoesNotContain("<table", body);
    }

    [Fact]
    public async Task PostCreate_ValidForm_RedirectsToEdit()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator, new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        HttpResponseMessage response = await PostCreateAsync(client, "Warehouse", "2", "65.5", "40");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Matches(@"^/Buildings/Edit/\d+$", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task PostCreate_ValidForm_SavesBuildingWithEveryFloorAtFloorOneSize()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);

        await PostCreateAsync(client, "Warehouse", "2", "65.5", "40");

        Building building = await LoadOnlyBuildingAsync(factory);
        Assert.Equal("Warehouse", building.Name);
        Assert.Equal(BuildingState.Setup, building.State);
        Assert.Equal(new[] { 1, 2 }, building.Floors.Select((Floor floor) => floor.Number).OrderBy((int number) => number));
        Assert.All(building.Floors, (Floor floor) =>
        {
            Assert.Equal(19964, floor.WidthMm);
            Assert.Equal(12192, floor.HeightMm);
            Assert.Equal(0, floor.OffsetXMm);
            Assert.Equal(0, floor.OffsetYMm);
        });
    }

    [Fact]
    public async Task PostCreate_BlankName_ShowsValidationError()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);

        HttpResponseMessage response = await PostCreateAsync(client, "", "1", "65.5", "40");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The Name field is required.", body);
    }

    [Fact]
    public async Task PostCreate_WidthOutOfRange_ShowsValidationError()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);

        HttpResponseMessage response = await PostCreateAsync(client, "Warehouse", "1", "0", "40");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The field Floor 1 width (ft) must be between 3 and 3000.", body);
    }

    [Fact]
    public async Task PostCreate_FloorCountOutOfRange_ShowsValidationError()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);

        HttpResponseMessage response = await PostCreateAsync(client, "Warehouse", "0", "65.5", "40");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The field Number of floors must be between 1 and 20.", body);
    }

    [Fact]
    public async Task GetIndex_AfterCreate_ListsBuildingWithFloorCount()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "3", "65.5", "40");

        HttpResponseMessage response = await client.GetAsync("/Buildings");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Contains("<table", body);
        Assert.Contains("Warehouse", body);
        Assert.Contains("<td>3</td>", body);
        Assert.DoesNotContain("building-empty", body);
    }

    [Fact]
    public async Task GetEdit_UnknownId_ReturnsNotFound()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);

        HttpResponseMessage response = await client.GetAsync("/Buildings/Edit/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetEdit_UnknownFloor_ReturnsNotFound()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "2", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);

        HttpResponseMessage response = await client.GetAsync($"/Buildings/Edit/{building.Id}?floor=3");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetEdit_NewBuilding_ShowsFloorPickerAndDrawsFloorOne()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "2", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);

        string body = await client.GetStringAsync($"/Buildings/Edit/{building.Id}");

        Assert.Contains($"href=\"/Buildings/Edit/{building.Id}?floor=2\"", body);
        Assert.Contains("aria-label=\"Floor 1\"", body);
        Assert.Contains("viewBox=\"0 0 19964 12192\"", body);
    }

    [Fact]
    public async Task PostEditFloor_ValidForm_SavesSizeAndOffsetOfThatFloorOnly()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator, new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await PostCreateAsync(client, "Warehouse", "2", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);

        HttpResponseMessage response = await PostEditFloorAsync(client, building.Id, 2, "30", "20", "10", "5");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Buildings/Edit/{building.Id}?floor=2", response.Headers.Location?.OriginalString);
        Building saved = await LoadOnlyBuildingAsync(factory);
        Floor firstFloor = saved.Floors.Single((Floor floor) => floor.Number == 1);
        Floor secondFloor = saved.Floors.Single((Floor floor) => floor.Number == 2);
        Assert.Equal(19964, firstFloor.WidthMm);
        Assert.Equal(9144, secondFloor.WidthMm);
        Assert.Equal(6096, secondFloor.HeightMm);
        Assert.Equal(3048, secondFloor.OffsetXMm);
        Assert.Equal(1524, secondFloor.OffsetYMm);
    }

    [Fact]
    public async Task PostEditFloor_WidthOutOfRange_ShowsValidationErrorAndSavesNothing()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "1", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);

        HttpResponseMessage response = await PostEditFloorAsync(client, building.Id, 1, "0", "20", "0", "0");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The field Width (ft) must be between 3 and 3000.", body);
        Building saved = await LoadOnlyBuildingAsync(factory);
        Assert.Equal(19964, saved.Floors.Single().WidthMm);
    }

    private static async Task<Building> LoadOnlyBuildingAsync(ShelverWebApplicationFactory factory)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ShelverDbContext database = scope.ServiceProvider.GetRequiredService<ShelverDbContext>();
        return await database.Buildings.Include((Building building) => building.Floors).SingleAsync();
    }

    private static async Task<HttpResponseMessage> PostCreateAsync(HttpClient client, string name, string floorCount, string widthFeet, string heightFeet)
    {
        Dictionary<string, string> fields = new Dictionary<string, string>
        {
            ["Name"] = name,
            ["FloorCount"] = floorCount,
            ["WidthFeet"] = widthFeet,
            ["HeightFeet"] = heightFeet
        };
        return await ShelverWebApplicationFactory.PostFormAsync(client, "/Buildings/Create", "/Buildings/Create", fields);
    }

    // The fields carry the FloorForm prefix because the editor page names them through its
    // FloorForm property.
    private static async Task<HttpResponseMessage> PostEditFloorAsync(HttpClient client, int buildingId, int floorNumber, string widthFeet, string heightFeet, string offsetXFeet, string offsetYFeet)
    {
        Dictionary<string, string> fields = new Dictionary<string, string>
        {
            ["FloorForm.WidthFeet"] = widthFeet,
            ["FloorForm.HeightFeet"] = heightFeet,
            ["FloorForm.OffsetXFeet"] = offsetXFeet,
            ["FloorForm.OffsetYFeet"] = offsetYFeet
        };
        return await ShelverWebApplicationFactory.PostFormAsync(client, $"/Buildings/Edit/{buildingId}?floor={floorNumber}", $"/Buildings/EditFloor/{buildingId}?floor={floorNumber}", fields);
    }
}
