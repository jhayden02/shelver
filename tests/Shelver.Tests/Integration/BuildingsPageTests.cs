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
    public async Task PostCreate_ValidForm_SavesBuildingWithEveryFloorAtFloorOneSize()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);

        await PostCreateAsync(client, "Warehouse", "2", "65.5", "40");

        Building building = await LoadOnlyBuildingAsync(factory);
        Assert.Equal("Warehouse", building.Name);
        Assert.Equal(new[] { 1, 2 }, building.Floors.Select((Floor floor) => floor.Number).OrderBy((int number) => number));
        Assert.All(building.Floors, (Floor floor) =>
        {
            Assert.Equal(19964, floor.WidthMm);
            Assert.Equal(12192, floor.HeightMm);
        });
    }

    [Fact]
    public async Task PostCreate_InvalidFields_ShowsEveryErrorAndSavesNothing()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);

        HttpResponseMessage response = await PostCreateAsync(client, "", "0", "0", "40");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The Name field is required.", body);
        Assert.Contains("The field Number of floors must be between 1 and 20.", body);
        Assert.Contains("The field Floor 1 width (ft) must be between 3 and 3000.", body);
        using IServiceScope scope = factory.Services.CreateScope();
        Assert.Empty(scope.ServiceProvider.GetRequiredService<ShelverDbContext>().Buildings);
    }

    [Fact]
    public async Task PostEditFloor_ValidForm_SavesSizeOfThatFloorOnly()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator, new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await PostCreateAsync(client, "Warehouse", "2", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);

        HttpResponseMessage response = await PostEditFloorAsync(client, building.Id, 2, "30", "20");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Buildings/Edit/{building.Id}?floor=2", response.Headers.Location?.OriginalString);
        Building saved = await LoadOnlyBuildingAsync(factory);
        Floor firstFloor = saved.Floors.Single((Floor floor) => floor.Number == 1);
        Floor secondFloor = saved.Floors.Single((Floor floor) => floor.Number == 2);
        Assert.Equal(19964, firstFloor.WidthMm);
        Assert.Equal(9144, secondFloor.WidthMm);
        Assert.Equal(6096, secondFloor.HeightMm);
    }

    [Fact]
    public async Task PostEditFloor_WidthOutOfRange_ShowsValidationErrorAndSavesNothing()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "1", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);

        HttpResponseMessage response = await PostEditFloorAsync(client, building.Id, 1, "0", "20");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The field Width (ft) must be between 3 and 3000.", body);
        Building saved = await LoadOnlyBuildingAsync(factory);
        Assert.Equal(19964, saved.Floors.Single().WidthMm);
    }

    [Fact]
    public async Task PostEditFloor_WouldLeaveWallOutside_ShowsErrorAndSavesNothing()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "1", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);
        await AddWallAsync(factory, 0, 6000, 15000, 6000);

        HttpResponseMessage response = await PostEditFloorAsync(client, building.Id, 1, "30", "40");
        string body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("A wall must lie within floor 1.", body);
        Assert.Equal(19964, (await LoadOnlyBuildingAsync(factory)).Floors.Single().WidthMm);
    }

    [Fact]
    public async Task PostRename_ValidName_SavesTrimmedNameAndReturnsToSameFloor()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator, new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await PostCreateAsync(client, "Warehouse", "2", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);

        HttpResponseMessage response = await PostRenameAsync(client, building.Id, 2, "  Annex  ");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Buildings/Edit/{building.Id}?floor=2", response.Headers.Location?.OriginalString);
        Assert.Equal("Annex", (await LoadOnlyBuildingAsync(factory)).Name);
    }

    [Fact]
    public async Task PostRename_BlankName_ShowsErrorAndKeepsName()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "1", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);

        HttpResponseMessage response = await PostRenameAsync(client, building.Id, 1, " ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("The Name field is required.", await response.Content.ReadAsStringAsync());
        Assert.Equal("Warehouse", (await LoadOnlyBuildingAsync(factory)).Name);
    }

    [Fact]
    public async Task PostAddWall_AddsHorizontalWallAcrossMiddleHalfOfFloor()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "1", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);

        HttpResponseMessage response = await ShelverWebApplicationFactory.PostFormAsync(client, $"/Buildings/Edit/{building.Id}?floor=1", $"/Buildings/AddWall/{building.Id}?floor=1", new Dictionary<string, string>());

        Wall wall = Assert.Single(await LoadWallsAsync(factory));
        Assert.Equal((4991, 6096, 14973, 6096), (wall.StartX, wall.StartY, wall.EndX, wall.EndY));
        Assert.Equal(wall.Id.ToString(), await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PostMoveWall_VerticalInsideFloor_SavesIt()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "1", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);
        int wallId = await AddWallAsync(factory, 0, 6000, 15000, 6000);

        HttpResponseMessage response = await PostMoveWallAsync(client, building.Id, wallId, 3000, 0, 3000, 12192);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Wall wall = Assert.Single(await LoadWallsAsync(factory));
        Assert.Equal((3000, 0, 3000, 12192), (wall.StartX, wall.StartY, wall.EndX, wall.EndY));
    }

    [Theory]
    [InlineData(0, 0, 3000, 3000, "A wall must be horizontal or vertical.")]
    [InlineData(3000, 3000, 3000, 3000, "A wall must have a length.")]
    [InlineData(0, 6000, 20000, 6000, "A wall must lie within floor 1.")]
    [InlineData(0, 6000, 800, 6000, "Every door must fit on its wall.")]
    public async Task PostMoveWall_BreaksRule_RefusesWithReasonAndSavesNothing(int startX, int startY, int endX, int endY, string reason)
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "1", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);
        int wallId = await AddWallAsync(factory, 0, 6000, 15000, 6000, 1000);

        HttpResponseMessage response = await PostMoveWallAsync(client, building.Id, wallId, startX, startY, endX, endY);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(reason, await response.Content.ReadAsStringAsync());
        Wall wall = Assert.Single(await LoadWallsAsync(factory));
        Assert.Equal((0, 6000, 15000, 6000), (wall.StartX, wall.StartY, wall.EndX, wall.EndY));
    }

    [Fact]
    public async Task PostMoveWall_WallOnAnotherFloor_ReturnsNotFound()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "2", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);
        int wallId = await AddWallAsync(factory, 0, 6000, 15000, 6000, floorNumber: 2);

        HttpResponseMessage response = await PostMoveWallAsync(client, building.Id, wallId, 0, 3000, 15000, 3000);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task PostDeleteWall_DeletesWallAndItsDoors()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "1", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);
        int wallId = await AddWallAsync(factory, 0, 6000, 15000, 6000, 1000);

        await ShelverWebApplicationFactory.PostFormAsync(client, $"/Buildings/Edit/{building.Id}?floor=1", $"/Buildings/DeleteWall/{building.Id}?floor=1", new Dictionary<string, string> { ["wallId"] = wallId.ToString() });

        using IServiceScope scope = factory.Services.CreateScope();
        ShelverDbContext database = scope.ServiceProvider.GetRequiredService<ShelverDbContext>();
        Assert.Empty(database.Walls);
        Assert.Empty(database.Doors);
    }

    [Fact]
    public async Task PostAddDoor_EmptyWall_AddsSingleDoorAtItsMiddle()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "1", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);
        int wallId = await AddWallAsync(factory, 0, 6000, 15000, 6000);

        HttpResponseMessage response = await PostEditorAsync(client, building.Id, "AddDoor", new Dictionary<string, string> { ["wallId"] = wallId.ToString() });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Door door = Assert.Single(await LoadDoorsAsync(factory));
        Assert.Equal((7500, DoorKind.Single), (door.OffsetMm, door.Kind));
    }

    [Fact]
    public async Task PostAddDoor_MiddleTaken_RefusesWithReasonAndSavesNothing()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "1", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);
        int wallId = await AddWallAsync(factory, 0, 6000, 15000, 6000, 7500);

        HttpResponseMessage response = await PostEditorAsync(client, building.Id, "AddDoor", new Dictionary<string, string> { ["wallId"] = wallId.ToString() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Doors on a wall cannot overlap.", await response.Content.ReadAsStringAsync());
        Assert.Single(await LoadDoorsAsync(factory));
    }

    [Theory]
    [InlineData(5000, HttpStatusCode.NoContent, "")]
    [InlineData(1500, HttpStatusCode.BadRequest, "Doors on a wall cannot overlap.")]
    [InlineData(14800, HttpStatusCode.BadRequest, "Every door must fit on its wall.")]
    public async Task PostMoveDoor_NewOffset_SavesItOnlyWhenRulesAllow(int offsetMm, HttpStatusCode expectedStatus, string reason)
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "1", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);
        int wallId = await AddWallAsync(factory, 0, 6000, 15000, 6000, 1000);
        int movedDoorId = await AddDoorAsync(factory, wallId, 10000);

        HttpResponseMessage response = await PostEditorAsync(client, building.Id, "MoveDoor", new Dictionary<string, string> { ["doorId"] = movedDoorId.ToString(), ["offsetMm"] = offsetMm.ToString() });

        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal(reason, await response.Content.ReadAsStringAsync());
        int expectedOffset = expectedStatus == HttpStatusCode.NoContent ? offsetMm : 10000;
        Assert.Equal(expectedOffset, (await LoadDoorsAsync(factory)).Single((Door door) => door.Id == movedDoorId).OffsetMm);
    }

    [Theory]
    [InlineData(5000, HttpStatusCode.NoContent, DoorKind.Double)]
    [InlineData(2000, HttpStatusCode.BadRequest, DoorKind.Single)]
    public async Task PostChangeDoor_Kind_MakesDoubleOnlyWhenItFits(int otherDoorOffsetMm, HttpStatusCode expectedStatus, DoorKind expectedKind)
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "1", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);
        int wallId = await AddWallAsync(factory, 0, 6000, 15000, 6000, otherDoorOffsetMm);
        int doorId = await AddDoorAsync(factory, wallId, 1000);

        HttpResponseMessage response = await PostEditorAsync(client, building.Id, "ChangeDoor", new Dictionary<string, string> { ["doorId"] = doorId.ToString(), ["change"] = "kind" });

        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal(expectedKind, (await LoadDoorsAsync(factory)).Single((Door door) => door.Id == doorId).Kind);
    }

    [Fact]
    public async Task PostDeleteDoor_DeletesOnlyThatDoor()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "1", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);
        int wallId = await AddWallAsync(factory, 0, 6000, 15000, 6000, 1000);
        int deletedDoorId = await AddDoorAsync(factory, wallId, 10000);

        HttpResponseMessage response = await PostEditorAsync(client, building.Id, "DeleteDoor", new Dictionary<string, string> { ["doorId"] = deletedDoorId.ToString() });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(1000, Assert.Single(await LoadDoorsAsync(factory)).OffsetMm);
    }

    [Fact]
    public async Task PostMoveDoor_DoorOnAnotherFloor_ReturnsNotFound()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        await PostCreateAsync(client, "Warehouse", "2", "65.5", "40");
        Building building = await LoadOnlyBuildingAsync(factory);
        await AddWallAsync(factory, 0, 6000, 15000, 6000, 1000, floorNumber: 2);
        int doorId = (await LoadDoorsAsync(factory)).Single().Id;

        HttpResponseMessage response = await PostEditorAsync(client, building.Id, "MoveDoor", new Dictionary<string, string> { ["doorId"] = doorId.ToString(), ["offsetMm"] = "2000" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // This posts to one of the editor's actions on floor 1, as the editor's script does.
    private static async Task<HttpResponseMessage> PostEditorAsync(HttpClient client, int buildingId, string action, Dictionary<string, string> fields)
    {
        return await ShelverWebApplicationFactory.PostFormAsync(client, $"/Buildings/Edit/{buildingId}?floor=1", $"/Buildings/{action}/{buildingId}?floor=1", fields);
    }

    private static async Task<int> AddDoorAsync(ShelverWebApplicationFactory factory, int wallId, int offsetMm)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ShelverDbContext database = scope.ServiceProvider.GetRequiredService<ShelverDbContext>();
        Door door = new Door { WallId = wallId, OffsetMm = offsetMm };
        database.Doors.Add(door);
        await database.SaveChangesAsync();
        return door.Id;
    }

    private static async Task<List<Door>> LoadDoorsAsync(ShelverWebApplicationFactory factory)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ShelverDbContext>().Doors.ToListAsync();
    }

    // This saves a wall straight to the database, with one door when an offset is given.
    private static async Task<int> AddWallAsync(ShelverWebApplicationFactory factory, int startX, int startY, int endX, int endY, int? doorOffsetMm = null, int floorNumber = 1)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ShelverDbContext database = scope.ServiceProvider.GetRequiredService<ShelverDbContext>();
        Floor floor = await database.Floors.SingleAsync((Floor candidate) => candidate.Number == floorNumber);
        Wall wall = new Wall { FloorId = floor.Id, StartX = startX, StartY = startY, EndX = endX, EndY = endY };
        if (doorOffsetMm != null)
        {
            wall.Doors.Add(new Door { OffsetMm = doorOffsetMm.Value });
        }
        database.Walls.Add(wall);
        await database.SaveChangesAsync();
        return wall.Id;
    }

    private static async Task<List<Wall>> LoadWallsAsync(ShelverWebApplicationFactory factory)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ShelverDbContext>().Walls.ToListAsync();
    }

    private static async Task<HttpResponseMessage> PostMoveWallAsync(HttpClient client, int buildingId, int wallId, int startX, int startY, int endX, int endY)
    {
        Dictionary<string, string> fields = new Dictionary<string, string>
        {
            ["wallId"] = wallId.ToString(),
            ["startX"] = startX.ToString(),
            ["startY"] = startY.ToString(),
            ["endX"] = endX.ToString(),
            ["endY"] = endY.ToString()
        };
        return await ShelverWebApplicationFactory.PostFormAsync(client, $"/Buildings/Edit/{buildingId}?floor=1", $"/Buildings/MoveWall/{buildingId}?floor=1", fields);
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
    private static async Task<HttpResponseMessage> PostEditFloorAsync(HttpClient client, int buildingId, int floorNumber, string widthFeet, string heightFeet)
    {
        Dictionary<string, string> fields = new Dictionary<string, string>
        {
            ["FloorForm.WidthFeet"] = widthFeet,
            ["FloorForm.HeightFeet"] = heightFeet
        };
        return await ShelverWebApplicationFactory.PostFormAsync(client, $"/Buildings/Edit/{buildingId}?floor={floorNumber}", $"/Buildings/EditFloor/{buildingId}?floor={floorNumber}", fields);
    }

    // The field carries the RenameForm prefix because the editor page names it through its
    // RenameForm property.
    private static async Task<HttpResponseMessage> PostRenameAsync(HttpClient client, int buildingId, int floorNumber, string name)
    {
        Dictionary<string, string> fields = new Dictionary<string, string> { ["RenameForm.Name"] = name };
        return await ShelverWebApplicationFactory.PostFormAsync(client, $"/Buildings/Edit/{buildingId}?floor={floorNumber}", $"/Buildings/Rename/{buildingId}?floor={floorNumber}", fields);
    }
}
