/***********************************************************************************************
*
*   ShelfEditorTests.cs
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
using Shelver.Store;

namespace Shelver.Tests.Integration;

// Each test starts with one building whose floor 1 is 19964 by 12192 mm (65.5 by 40 ft), and
// uses the in-memory store in place of Shopify.
public class ShelfEditorTests
{
    [Fact]
    public async Task PostAddShelf_ValidForm_SavesShelfInMiddleOfFloorWithStoreEntry()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (HttpClient client, int buildingId) = await CreateBuildingAsync(factory);

        HttpResponseMessage response = await PostAddShelfAsync(client, buildingId, "B6", "4", "2", "5");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Shelf shelf = Assert.Single(await LoadShelvesAsync(factory));
        Assert.Equal(shelf.Id.ToString(), await response.Content.ReadAsStringAsync());
        Assert.Equal(("B6", 1219, 610, 9372, 5791, 5), (shelf.Name, shelf.WidthMm, shelf.DepthMm, shelf.LeftMm, shelf.TopMm, shelf.LevelCount));
        ShelfEntry entry = Assert.Single(factory.Store.GetShelfEntries());
        Assert.Equal((shelf.StoreEntryId, "B6", 5), (entry.Id, entry.Name, entry.LevelCount));
    }

    [Fact]
    public async Task PostAddShelf_NameTakenInAnotherCase_RefusesAndCreatesNoEntry()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (HttpClient client, int buildingId) = await CreateBuildingAsync(factory);
        await SaveShelfAsync(factory, "B6", 1000, 1000);

        HttpResponseMessage response = await PostAddShelfAsync(client, buildingId, "b6", "4", "2", "5");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Another shelf is already named b6.", await response.Content.ReadAsStringAsync());
        Assert.Single(await LoadShelvesAsync(factory));
        Assert.Empty(factory.Store.GetShelfEntries());
    }

    [Fact]
    public async Task PostAddShelf_LevelsOutOfRange_RefusesWithFieldError()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (HttpClient client, int buildingId) = await CreateBuildingAsync(factory);

        HttpResponseMessage response = await PostAddShelfAsync(client, buildingId, "B6", "4", "2", "0");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("The field Levels must be between 1 and 20.", await response.Content.ReadAsStringAsync());
        Assert.Empty(await LoadShelvesAsync(factory));
    }

    [Fact]
    public async Task PostAddShelf_StoreRefuses_SavesNothing()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (HttpClient client, int buildingId) = await CreateBuildingAsync(factory);
        factory.Store.RefuseShelfChangesWith = "Shopify is down.";

        HttpResponseMessage response = await PostAddShelfAsync(client, buildingId, "B6", "4", "2", "5");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("Shopify is down.", await response.Content.ReadAsStringAsync());
        Assert.Empty(await LoadShelvesAsync(factory));
    }

    // A wall runs down x = 3000, covering 2925 to 3075, and shelf C1 (1219 by 610) sits at
    // (10000, 1000). Shelf B6 is the same size.
    [Theory]
    [InlineData(3075, 1000, "")]
    [InlineData(3000, 1000, "Shelf B6 cannot overlap a wall.")]
    [InlineData(8781, 1000, "")]
    [InlineData(9000, 1200, "Shelves C1 and B6 cannot overlap.")]
    [InlineData(19000, 1000, "Shelf B6 must lie within floor 1.")]
    public async Task PostMoveShelf_NewPosition_SavesItOnlyWhenRulesAllow(int leftMm, int topMm, string reason)
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (HttpClient client, int buildingId) = await CreateBuildingAsync(factory);
        await SaveWallAsync(factory, 3000, 0, 3000, 12192);
        await SaveShelfAsync(factory, "C1", 10000, 1000);
        int shelfId = await SaveShelfAsync(factory, "B6", 15000, 8000);

        HttpResponseMessage response = await PostEditorAsync(client, buildingId, "MoveShelf", new Dictionary<string, string> { ["shelfId"] = shelfId.ToString(), ["leftMm"] = leftMm.ToString(), ["topMm"] = topMm.ToString() });

        Assert.Equal(reason == "" ? HttpStatusCode.NoContent : HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(reason, await response.Content.ReadAsStringAsync());
        Shelf shelf = (await LoadShelvesAsync(factory)).Single((Shelf candidate) => candidate.Id == shelfId);
        Assert.Equal(reason == "" ? (leftMm, topMm) : (15000, 8000), (shelf.LeftMm, shelf.TopMm));
    }

    [Fact]
    public async Task PostMoveWall_OntoShelf_RefusesWithReason()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (HttpClient client, int buildingId) = await CreateBuildingAsync(factory);
        int wallId = await SaveWallAsync(factory, 3000, 0, 3000, 12192);
        await SaveShelfAsync(factory, "B6", 10000, 1000);

        HttpResponseMessage response = await PostEditorAsync(client, buildingId, "MoveWall", new Dictionary<string, string> { ["wallId"] = wallId.ToString(), ["startX"] = "10500", ["startY"] = "0", ["endX"] = "10500", ["endY"] = "12192" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Shelf B6 cannot overlap a wall.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PostRotateShelf_TurnsItAQuarterAboutItsCenter()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (HttpClient client, int buildingId) = await CreateBuildingAsync(factory);
        int shelfId = await SaveShelfAsync(factory, "B6", 9372, 5791);

        HttpResponseMessage response = await PostEditorAsync(client, buildingId, "RotateShelf", new Dictionary<string, string> { ["shelfId"] = shelfId.ToString() });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Shelf shelf = Assert.Single(await LoadShelvesAsync(factory));
        Assert.Equal((90, 9677, 5487, 610, 1219), (shelf.RotationDegrees, shelf.LeftMm, shelf.TopMm, shelf.FootprintWidthMm, shelf.FootprintHeightMm));
    }

    [Fact]
    public async Task PostEditShelf_NewNameSizeAndLevels_SavesThemAndUpdatesEntry()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (HttpClient client, int buildingId) = await CreateBuildingAsync(factory);
        await PostAddShelfAsync(client, buildingId, "B6", "4", "2", "5");
        int shelfId = Assert.Single(await LoadShelvesAsync(factory)).Id;

        HttpResponseMessage response = await PostEditShelfAsync(client, buildingId, shelfId, "B7", "6", "2", "3");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Shelf shelf = Assert.Single(await LoadShelvesAsync(factory));
        Assert.Equal(("B7", 1829, 3), (shelf.Name, shelf.WidthMm, shelf.LevelCount));
        ShelfEntry entry = Assert.Single(factory.Store.GetShelfEntries());
        Assert.Equal(("B7", 3), (entry.Name, entry.LevelCount));
    }

    [Fact]
    public async Task PostEditShelf_StoreRefusesRename_SavesNothing()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (HttpClient client, int buildingId) = await CreateBuildingAsync(factory);
        await PostAddShelfAsync(client, buildingId, "B6", "4", "2", "5");
        int shelfId = Assert.Single(await LoadShelvesAsync(factory)).Id;
        factory.Store.RefuseShelfChangesWith = "Shopify is down.";

        HttpResponseMessage response = await PostEditShelfAsync(client, buildingId, shelfId, "B7", "4", "2", "5");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal("B6", Assert.Single(await LoadShelvesAsync(factory)).Name);
        Assert.Equal("B6", Assert.Single(factory.Store.GetShelfEntries()).Name);
    }

    [Fact]
    public async Task PostEditShelf_Rename_RewritesPrintableLocationOfVariantsOnIt()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (HttpClient client, int buildingId) = await CreateBuildingAsync(factory);
        await PostAddShelfAsync(client, buildingId, "B6", "4", "2", "5");
        await SaveShelfAsync(factory, "C1", 1000, 1000, await factory.Store.CreateShelfAsync(new ShelfEntry { Name = "C1", LevelCount = 5 }));
        List<Shelf> shelves = await LoadShelvesAsync(factory);
        Shelf renamed = shelves.Single((Shelf shelf) => shelf.Name == "B6");
        string variantId = factory.Store.AddVariant("Hammer");
        await PlaceVariantAsync(factory, variantId, shelves);

        HttpResponseMessage response = await PostEditShelfAsync(client, buildingId, renamed.Id, "D2", "4", "2", "5");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("C1, D2", Assert.Single(await factory.Store.GetVariantsAsync(new List<string> { variantId })).LocationText);
    }

    [Fact]
    public async Task PostEditShelf_FewerLevels_MovesVariantsOffRemovedLevels()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (HttpClient client, int buildingId) = await CreateBuildingAsync(factory);
        await PostAddShelfAsync(client, buildingId, "B6", "4", "2", "5");
        Shelf shelf = Assert.Single(await LoadShelvesAsync(factory));
        string keptId = factory.Store.AddVariant("Hammer");
        string movedId = factory.Store.AddVariant("Wrench");
        await factory.Store.SetVariantShelvesAsync(new List<VariantShelves> { new VariantShelves { VariantId = keptId, Shelves = new List<ShelfPlacement> { new ShelfPlacement { ShelfId = shelf.StoreEntryId, Levels = new List<int> { 2, 5 } } } }, new VariantShelves { VariantId = movedId, Shelves = new List<ShelfPlacement> { new ShelfPlacement { ShelfId = shelf.StoreEntryId, Levels = new List<int> { 4 } } } } });

        HttpResponseMessage response = await PostEditShelfAsync(client, buildingId, shelf.Id, "B6", "4", "2", "3");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        List<StoreVariant> variants = await factory.Store.GetVariantsAsync(new List<string> { keptId, movedId });
        Assert.Equal(new List<int> { 2 }, Assert.Single(variants.Single((StoreVariant variant) => variant.Id == keptId).Shelves).Levels);
        Assert.Empty(Assert.Single(variants.Single((StoreVariant variant) => variant.Id == movedId).Shelves).Levels);
    }

    [Fact]
    public async Task PostDeleteShelf_DeletesShelfAndEntryAndTakesVariantsOffIt()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (HttpClient client, int buildingId) = await CreateBuildingAsync(factory);
        await PostAddShelfAsync(client, buildingId, "B6", "4", "2", "5");
        await SaveShelfAsync(factory, "C1", 1000, 1000, await factory.Store.CreateShelfAsync(new ShelfEntry { Name = "C1", LevelCount = 5 }));
        List<Shelf> shelves = await LoadShelvesAsync(factory);
        Shelf deleted = shelves.Single((Shelf shelf) => shelf.Name == "B6");
        Shelf kept = shelves.Single((Shelf shelf) => shelf.Name == "C1");
        string onBothId = factory.Store.AddVariant("Hammer");
        string onDeletedOnlyId = factory.Store.AddVariant("Wrench");
        await PlaceVariantAsync(factory, onBothId, shelves);
        await PlaceVariantAsync(factory, onDeletedOnlyId, new List<Shelf> { deleted });

        HttpResponseMessage response = await PostEditorAsync(client, buildingId, "DeleteShelf", new Dictionary<string, string> { ["shelfId"] = deleted.Id.ToString() });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("C1", Assert.Single(await LoadShelvesAsync(factory)).Name);
        Assert.Equal(kept.StoreEntryId, Assert.Single(factory.Store.GetShelfEntries()).Id);
        StoreVariant onBoth = Assert.Single(await factory.Store.GetVariantsAsync(new List<string> { onBothId }));
        Assert.Equal((kept.StoreEntryId, "C1"), (Assert.Single(onBoth.Shelves).ShelfId, onBoth.LocationText));
        StoreVariant onDeletedOnly = Assert.Single(await factory.Store.GetVariantsAsync(new List<string> { onDeletedOnlyId }));
        Assert.Equal((0, ""), (onDeletedOnly.Shelves.Count, onDeletedOnly.LocationText));
    }

    // This puts the variant on the shelves through the writer, so its printable location is
    // written too.
    private static async Task PlaceVariantAsync(ShelverWebApplicationFactory factory, string variantId, List<Shelf> shelves)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        VariantShelfWriter writer = scope.ServiceProvider.GetRequiredService<VariantShelfWriter>();
        await writer.ChangeShelvesAsync(new List<string> { variantId }, (StoreVariant variant) => shelves.Select((Shelf shelf) => new ShelfPlacement { ShelfId = shelf.StoreEntryId }).ToList());
    }

    private static async Task<(HttpClient Client, int BuildingId)> CreateBuildingAsync(ShelverWebApplicationFactory factory)
    {
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Administrator);
        Dictionary<string, string> fields = new Dictionary<string, string> { ["Name"] = "Warehouse", ["FloorCount"] = "1", ["WidthFeet"] = "65.5", ["HeightFeet"] = "40" };
        await ShelverWebApplicationFactory.PostFormAsync(client, "/Buildings/Create", "/Buildings/Create", fields);
        using IServiceScope scope = factory.Services.CreateScope();
        int buildingId = await scope.ServiceProvider.GetRequiredService<ShelverDbContext>().Buildings.Select((Building building) => building.Id).SingleAsync();
        return (client, buildingId);
    }

    // This posts to one of the editor's actions on floor 1, as the editor's script does.
    private static async Task<HttpResponseMessage> PostEditorAsync(HttpClient client, int buildingId, string action, Dictionary<string, string> fields)
    {
        return await ShelverWebApplicationFactory.PostFormAsync(client, $"/Buildings/Edit/{buildingId}?floor=1", $"/Buildings/{action}/{buildingId}?floor=1", fields);
    }

    private static async Task<HttpResponseMessage> PostAddShelfAsync(HttpClient client, int buildingId, string name, string widthFeet, string depthFeet, string levelCount)
    {
        return await PostEditorAsync(client, buildingId, "AddShelf", new Dictionary<string, string> { ["Name"] = name, ["WidthFeet"] = widthFeet, ["DepthFeet"] = depthFeet, ["LevelCount"] = levelCount });
    }

    private static async Task<HttpResponseMessage> PostEditShelfAsync(HttpClient client, int buildingId, int shelfId, string name, string widthFeet, string depthFeet, string levelCount)
    {
        return await PostEditorAsync(client, buildingId, "EditShelf", new Dictionary<string, string> { ["shelfId"] = shelfId.ToString(), ["Name"] = name, ["WidthFeet"] = widthFeet, ["DepthFeet"] = depthFeet, ["LevelCount"] = levelCount });
    }

    // This saves a 1219 by 610 mm shelf straight to the database, by default without a store
    // entry.
    private static async Task<int> SaveShelfAsync(ShelverWebApplicationFactory factory, string name, int leftMm, int topMm, string storeEntryId = "")
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ShelverDbContext database = scope.ServiceProvider.GetRequiredService<ShelverDbContext>();
        Floor floor = await database.Floors.SingleAsync();
        Shelf shelf = new Shelf { FloorId = floor.Id, Name = name, LeftMm = leftMm, TopMm = topMm, WidthMm = 1219, DepthMm = 610, LevelCount = 5, StoreEntryId = storeEntryId };
        database.Shelves.Add(shelf);
        await database.SaveChangesAsync();
        return shelf.Id;
    }

    private static async Task<int> SaveWallAsync(ShelverWebApplicationFactory factory, int startX, int startY, int endX, int endY)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ShelverDbContext database = scope.ServiceProvider.GetRequiredService<ShelverDbContext>();
        Floor floor = await database.Floors.SingleAsync();
        Wall wall = new Wall { FloorId = floor.Id, StartX = startX, StartY = startY, EndX = endX, EndY = endY };
        database.Walls.Add(wall);
        await database.SaveChangesAsync();
        return wall.Id;
    }

    private static async Task<List<Shelf>> LoadShelvesAsync(ShelverWebApplicationFactory factory)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ShelverDbContext>().Shelves.ToListAsync();
    }
}
