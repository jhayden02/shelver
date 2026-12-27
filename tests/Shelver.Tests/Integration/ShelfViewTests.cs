/***********************************************************************************************
*
*   ShelfViewTests.cs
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

// Each test has shelf B6 with 3 levels and shelf C1, both with store entries, and uses the
// in-memory store in place of Shopify. The client follows the redirect after each change, so
// a change's response is the shelf view it returns to.
public class ShelfViewTests
{
    [Fact]
    public async Task GetShelf_ShowsLevelsTopToBottomThenUnplaced()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        await PlaceAsync(factory, "Hammer", new ShelfPlacement { ShelfId = b6.StoreEntryId, Levels = new List<int> { 2 } }, new ShelfPlacement { ShelfId = c1.StoreEntryId });
        await PlaceAsync(factory, "Wrench", new ShelfPlacement { ShelfId = b6.StoreEntryId });
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync($"/Shelves/{b6.Id}");

        List<int> positions = new List<string> { "Level 3", "Level 2", "Hammer", "Also on C1", "Level 1", "Unplaced", "Wrench" }.Select((string text) => page.IndexOf(text)).ToList();
        Assert.DoesNotContain(-1, positions);
        Assert.Equal(positions.Order(), positions);
        Assert.DoesNotContain("name=\"selected\"", page);
    }

    [Fact]
    public async Task GetShelf_Viewing_TilesHoldDetailsToShowWhenSelected()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        string variantId = factory.Store.AddVariant("Hammer", sku: "HAM-1");
        await PutOnShelvesAsync(factory, variantId, new ShelfPlacement { ShelfId = b6.StoreEntryId, Levels = new List<int> { 2 } });
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync($"/Shelves/{b6.Id}");

        Assert.Contains("class=\"variant-tile-sku\">HAM-1<", page);
        Assert.Contains("class=\"variant-tile-details\"", page);
        Assert.Contains("Quantity: <span class=\"variant-quantity-number\">0</span>", page);
        Assert.Contains($"href=\"https://example.myshopify.com/admin/products/{variantId[(variantId.LastIndexOf('/') + 1)..]}/variants/{variantId[(variantId.LastIndexOf('/') + 1)..]}\" target=\"_blank\" rel=\"noopener\">View in Shopify</a>", page);
    }

    [Fact]
    public async Task GetShelf_Editing_TilesHoldNoDetails()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        await PlaceAsync(factory, "Hammer", new ShelfPlacement { ShelfId = b6.StoreEntryId, Levels = new List<int> { 2 } });
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync($"/Shelves/{b6.Id}?edit=true");

        Assert.Contains("name=\"selected\"", page);
        Assert.DoesNotContain("variant-tile-details", page);
        Assert.Contains("class=\"btn btn-edit\" aria-current=\"true\"", page);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?edit=true")]
    public async Task GetShelf_ShowLocationHighlightsTheShelfOnItsFloor(string query)
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);
        int buildingId;
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            buildingId = (await scope.ServiceProvider.GetRequiredService<ShelverDbContext>().Floors.SingleAsync()).BuildingId;
        }

        string page = await client.GetStringAsync($"/Shelves/{b6.Id}{query}");

        Assert.Contains($"href=\"/?building={buildingId}&amp;floor=1&amp;shelf={b6.Id}\">Show location</a>", page);
    }

    [Fact]
    public async Task GetShelf_DoesNotExist_SaysItMayHaveBeenDeleted()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        HttpResponseMessage response = await client.GetAsync("/Shelves/999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("It may have been deleted.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PostPlaceMove_SelectedLevel_MovesOnlyThatAppearance()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        string variantId = await PlaceAsync(factory, "Hammer", new ShelfPlacement { ShelfId = b6.StoreEntryId, Levels = new List<int> { 2, 3 } });
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        HttpResponseMessage response = await PostShelfAsync(client, b6.Id, "Place", new List<string> { $"{variantId}|2" }, 1, "move");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        StoreVariant variant = await LoadVariantAsync(factory, variantId);
        Assert.Equal(new List<int> { 1, 3 }, Assert.Single(variant.Shelves).Levels);
        Assert.Equal("B6-1, B6-3", variant.LocationText);
    }

    [Fact]
    public async Task PostPlaceMove_ToUnplaced_LeavesVariantUnplaced()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        string variantId = await PlaceAsync(factory, "Hammer", new ShelfPlacement { ShelfId = b6.StoreEntryId, Levels = new List<int> { 2 } });
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        await PostShelfAsync(client, b6.Id, "Place", new List<string> { $"{variantId}|2" }, 0, "move");

        ShelfPlacement placement = Assert.Single((await LoadVariantAsync(factory, variantId)).Shelves);
        Assert.Equal((b6.StoreEntryId, 0), (placement.ShelfId, placement.Levels.Count));
    }

    [Fact]
    public async Task PostPlaceCopy_KeepsCurrentLevel()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        string variantId = await PlaceAsync(factory, "Hammer", new ShelfPlacement { ShelfId = b6.StoreEntryId, Levels = new List<int> { 2 } });
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        await PostShelfAsync(client, b6.Id, "Place", new List<string> { $"{variantId}|2" }, 3, "copy");

        Assert.Equal(new List<int> { 2, 3 }, Assert.Single((await LoadVariantAsync(factory, variantId)).Shelves).Levels);
    }

    [Fact]
    public async Task PostRemove_OneOfTwoLevels_KeepsTheOther()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        string variantId = await PlaceAsync(factory, "Hammer", new ShelfPlacement { ShelfId = b6.StoreEntryId, Levels = new List<int> { 2, 3 } });
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        await PostShelfAsync(client, b6.Id, "Remove", new List<string> { $"{variantId}|3" }, null, null);

        Assert.Equal(new List<int> { 2 }, Assert.Single((await LoadVariantAsync(factory, variantId)).Shelves).Levels);
    }

    [Fact]
    public async Task PostRemove_LastLevelAndUnplaced_TakesVariantsOffShelf()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        string placedId = await PlaceAsync(factory, "Hammer", new ShelfPlacement { ShelfId = b6.StoreEntryId, Levels = new List<int> { 2 } }, new ShelfPlacement { ShelfId = c1.StoreEntryId });
        string unplacedId = await PlaceAsync(factory, "Wrench", new ShelfPlacement { ShelfId = b6.StoreEntryId });
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        await PostShelfAsync(client, b6.Id, "Remove", new List<string> { $"{placedId}|2", $"{unplacedId}|0" }, null, null);

        StoreVariant placed = await LoadVariantAsync(factory, placedId);
        Assert.Equal((c1.StoreEntryId, "C1"), (Assert.Single(placed.Shelves).ShelfId, placed.LocationText));
        StoreVariant unplaced = await LoadVariantAsync(factory, unplacedId);
        Assert.Equal((0, ""), (unplaced.Shelves.Count, unplaced.LocationText));
    }

    [Fact]
    public async Task PostPlace_NothingSelected_SaysSo()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        HttpResponseMessage response = await PostShelfAsync(client, b6.Id, "Place", new List<string>(), 1, "move");

        Assert.Contains("Select variants first.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PostPlace_NeitherMoveNorCopy_SaysSo()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        string variantId = await PlaceAsync(factory, "Hammer", new ShelfPlacement { ShelfId = b6.StoreEntryId, Levels = new List<int> { 2 } });
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        HttpResponseMessage response = await PostShelfAsync(client, b6.Id, "Place", new List<string> { $"{variantId}|2" }, 1, null);

        Assert.Contains("Choose Move or Copy first.", await response.Content.ReadAsStringAsync());
        Assert.Equal(new List<int> { 2 }, Assert.Single((await LoadVariantAsync(factory, variantId)).Shelves).Levels);
    }

    [Fact]
    public async Task GetShelf_Search_ShowsResultsWithTheirShelves()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        await PlaceAsync(factory, "Hammer", new ShelfPlacement { ShelfId = c1.StoreEntryId });
        factory.Store.AddVariant("Hammock");
        await ReloadCatalogAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync($"/Shelves/{b6.Id}?edit=true&adding=true&search=ham");

        Assert.Contains("On C1", page);
        Assert.Contains("On no shelf", page);
    }

    [Fact]
    public async Task GetSearch_ReturnsOnlyTheResults()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        factory.Store.AddVariant("Hammock");
        await ReloadCatalogAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string results = await client.GetStringAsync($"/Shelves/{b6.Id}/Search?search=ham");

        Assert.Contains("On no shelf", results);
        Assert.DoesNotContain("<html", results);
    }

    [Fact]
    public async Task GetSearch_ManyMatches_ShowsEveryOne()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        for (int number = 1; number <= 300; number++)
        {
            factory.Store.AddVariant($"Hammer {number}");
        }
        await ReloadCatalogAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string results = await client.GetStringAsync($"/Shelves/{b6.Id}/Search?search=ham");

        Assert.Equal(300, results.Split("name=\"variantId\"").Length - 1);
        Assert.Equal(1, results.Split("__RequestVerificationToken").Length - 1);
    }

    [Fact]
    public async Task GetShelf_AddingWithNoSearch_ListsEveryVariant()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        factory.Store.AddVariant("Hammer");
        factory.Store.AddVariant("Wrench");
        await ReloadCatalogAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync($"/Shelves/{b6.Id}?edit=true&adding=true");

        Assert.Contains("Hammer", page);
        Assert.Contains("Wrench", page);
    }

    [Fact]
    public async Task PostAdd_VariantDeleted_SaysItNoLongerExists()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        string variantId = factory.Store.AddVariant("Hammer");
        factory.Store.DeleteVariant(variantId);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        HttpResponseMessage response = await ShelverWebApplicationFactory.PostFormAsync(client, $"/Shelves/{b6.Id}?edit=true", $"/Shelves/{b6.Id}/Add", new Dictionary<string, string> { ["variantId"] = variantId, ["search"] = "ham" });

        Assert.Contains("That variant no longer exists in the store.", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("?edit=true", false)]
    [InlineData("?edit=true&adding=true", true)]
    [InlineData("?adding=true", false)]
    public async Task GetShelf_SearchShowsOnlyWhileAdding(string query, bool showsSearch)
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync($"/Shelves/{b6.Id}{query}");

        Assert.Equal(showsSearch, page.Contains("Search all variants by title or SKU"));
        Assert.Equal(showsSearch, page.Contains("shelf-add-done"));
    }

    [Fact]
    public async Task PostAdd_AddsVariantUnplaced()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        string variantId = factory.Store.AddVariant("Hammer");
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        HttpResponseMessage response = await ShelverWebApplicationFactory.PostFormAsync(client, $"/Shelves/{b6.Id}?edit=true", $"/Shelves/{b6.Id}/Add", new Dictionary<string, string> { ["variantId"] = variantId, ["search"] = "ham" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Search all variants by title or SKU", await response.Content.ReadAsStringAsync());
        StoreVariant variant = await LoadVariantAsync(factory, variantId);
        Assert.Equal((b6.StoreEntryId, 0, "B6"), (Assert.Single(variant.Shelves).ShelfId, variant.Shelves[0].Levels.Count, variant.LocationText));
    }

    [Fact]
    public async Task PostAudit_RecordsUserAndTime()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);
        Assert.Contains("Never audited", await client.GetStringAsync($"/Shelves/{b6.Id}"));
        DateTimeOffset before = factory.Clock.GetUtcNow();

        HttpResponseMessage response = await ShelverWebApplicationFactory.PostFormAsync(client, $"/Shelves/{b6.Id}", $"/Shelves/{b6.Id}/Audit", new Dictionary<string, string>());

        Assert.Contains("Last audited just now by auditor", await response.Content.ReadAsStringAsync());
        using IServiceScope scope = factory.Services.CreateScope();
        Shelf audited = await scope.ServiceProvider.GetRequiredService<ShelverDbContext>().Shelves.Include((Shelf shelf) => shelf.LastAuditedBy).SingleAsync((Shelf shelf) => shelf.Id == b6.Id);
        Assert.Equal("auditor", audited.LastAuditedBy!.UserName);
        Assert.True(audited.LastAuditedAt >= before);
    }

    [Theory]
    [InlineData(0.5, "just now")]
    [InlineData(1, "1 minute ago")]
    [InlineData(23, "23 minutes ago")]
    [InlineData(60, "1 hour ago")]
    [InlineData(4 * 60 + 59, "4 hours ago")]
    [InlineData(24 * 60, "1 day ago")]
    [InlineData(3 * 24 * 60 + 600, "3 days ago")]
    public async Task GetShelf_Audited_SaysHowLongAgo(double minutesAgo, string age)
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            ShelverDbContext database = scope.ServiceProvider.GetRequiredService<ShelverDbContext>();
            Shelf shelf = await database.Shelves.SingleAsync((Shelf candidate) => candidate.Id == b6.Id);
            shelf.LastAuditedAt = factory.Clock.GetUtcNow() - TimeSpan.FromMinutes(minutesAgo);
            shelf.LastAuditedByUserId = (await database.Users.SingleAsync((ShelverUser user) => user.UserName == "auditor")).Id;
            await database.SaveChangesAsync();
        }

        string page = await client.GetStringAsync($"/Shelves/{b6.Id}");

        Assert.Contains($"Last audited {age} by auditor", page);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("?edit=true", false)]
    public async Task GetShelf_AuditOfferedOnlyWhileViewing(string query, bool offersAudit)
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync($"/Shelves/{b6.Id}{query}");

        Assert.Equal(offersAudit, page.Contains($"/Shelves/{b6.Id}/Audit"));
    }

    [Fact]
    public async Task GetHome_LinksEachShelfToItsView()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync("/");

        Assert.Contains($"href=\"/Shelves/{b6.Id}\"", page);
    }

    // Both shelves are on floor 1 of one building, apart from each other.
    // The app reads its search copy at startup, so variants added after it need another read.
    private static async Task ReloadCatalogAsync(ShelverWebApplicationFactory factory)
    {
        await factory.Services.GetRequiredService<VariantCatalog>().ReloadAsync();
    }

    private static async Task<(Shelf B6, Shelf C1)> SaveShelvesAsync(ShelverWebApplicationFactory factory)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ShelverDbContext database = scope.ServiceProvider.GetRequiredService<ShelverDbContext>();
        Shelf b6 = new Shelf { Name = "B6", LeftMm = 1000, TopMm = 1000, WidthMm = 1219, DepthMm = 610, LevelCount = 3, StoreEntryId = await factory.Store.CreateShelfAsync(new ShelfEntry { Name = "B6", LevelCount = 3 }) };
        Shelf c1 = new Shelf { Name = "C1", LeftMm = 5000, TopMm = 1000, WidthMm = 1219, DepthMm = 610, LevelCount = 5, StoreEntryId = await factory.Store.CreateShelfAsync(new ShelfEntry { Name = "C1", LevelCount = 5 }) };
        database.Buildings.Add(new Building { Name = "Warehouse", Floors = new List<Floor> { new Floor { Number = 1, WidthMm = 10000, HeightMm = 10000, Shelves = new List<Shelf> { b6, c1 } } } });
        await database.SaveChangesAsync();
        return (b6, c1);
    }

    // These put a variant on the shelves through the writer, so its printable location is
    // written too. PlaceAsync adds the variant first.
    private static async Task<string> PlaceAsync(ShelverWebApplicationFactory factory, string productTitle, params ShelfPlacement[] shelves)
    {
        string variantId = factory.Store.AddVariant(productTitle);
        await PutOnShelvesAsync(factory, variantId, shelves);
        return variantId;
    }

    private static async Task PutOnShelvesAsync(ShelverWebApplicationFactory factory, string variantId, params ShelfPlacement[] shelves)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<VariantShelfWriter>().ChangeShelvesAsync(new List<string> { variantId }, (StoreVariant variant) => shelves.ToList());
    }

    private static async Task<StoreVariant> LoadVariantAsync(ShelverWebApplicationFactory factory, string variantId)
    {
        return Assert.Single(await factory.Store.GetVariantsAsync(new List<string> { variantId }));
    }

    // Selected appearances repeat one field name, so the form is built as a list of pairs.
    private static async Task<HttpResponseMessage> PostShelfAsync(HttpClient client, int shelfId, string action, List<string> selected, int? level, string? mode)
    {
        string page = await client.GetStringAsync($"/Shelves/{shelfId}?edit=true");
        List<KeyValuePair<string, string>> fields = selected.Select((string value) => new KeyValuePair<string, string>("selected", value)).ToList();
        if (level != null)
        {
            fields.Add(new KeyValuePair<string, string>("level", level.Value.ToString()));
        }
        if (mode != null)
        {
            fields.Add(new KeyValuePair<string, string>("mode", mode));
        }
        fields.Add(new KeyValuePair<string, string>("__RequestVerificationToken", ShelverWebApplicationFactory.ReadAntiforgeryToken(page)));
        return await client.PostAsync($"/Shelves/{shelfId}/{action}", new FormUrlEncodedContent(fields));
    }
}
