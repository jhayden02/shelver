/***********************************************************************************************
*
*   ProductsPageTests.cs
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



using System.Text.Encodings.Web;
using Microsoft.Extensions.DependencyInjection;
using Shelver.Data;
using Shelver.Models;
using Shelver.Store;

namespace Shelver.Tests.Integration;

// Each test has shelf B6 with 3 levels and shelf C1 with 5, on floor 1 of Warehouse, and uses
// the in-memory store in place of Shopify. Variants are placed through the writer, so their
// printable locations are written and the search copy is updated.
public class ProductsPageTests
{
    [Fact]
    public async Task GetProducts_NoSearch_ListsEveryVariantByName()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        await SaveShelvesAsync(factory);
        factory.Store.AddVariant("Zebra");
        factory.Store.AddVariant("Apple");
        await ReloadCatalogAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync("/Products");

        AssertInOrder(page, ">Apple<", ">Zebra<");
        Assert.Contains(">No shelf<", page);
        Assert.Contains(">Products</a>", page);
    }

    [Fact]
    public async Task GetProducts_SortedByStatus_ListsNoShelfThenUnplacedThenPlaced()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        await PlaceAsync(factory, "Apple", new ShelfPlacement { ShelfId = b6.StoreEntryId, Levels = new List<int> { 2 } });
        await PlaceAsync(factory, "Banana", new ShelfPlacement { ShelfId = b6.StoreEntryId, Levels = new List<int> { 2 } }, new ShelfPlacement { ShelfId = c1.StoreEntryId });
        factory.Store.AddVariant("Cherry");
        await ReloadCatalogAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string byName = await client.GetStringAsync("/Products");
        string byStatus = await client.GetStringAsync("/Products?sort=status");

        AssertInOrder(byName, ">Apple<", ">Banana<", ">Cherry<");
        AssertInOrder(byStatus, ">Cherry<", ">Banana<", ">Apple<");
        Assert.Contains(">B6-2<", byStatus);
    }

    [Fact]
    public async Task GetResults_ReturnsOnlyTheMatchingResults()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        await SaveShelvesAsync(factory);
        factory.Store.AddVariant("Hammock");
        factory.Store.AddVariant("Lantern");
        await ReloadCatalogAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string results = await client.GetStringAsync("/Products/Results?search=ham");

        Assert.Contains(">Hammock<", results);
        Assert.DoesNotContain(">Lantern<", results);
        Assert.DoesNotContain("<html", results);
    }

    [Fact]
    public async Task GetProducts_VariantChosen_ListsItsShelvesWithLinksAndBack()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        (Shelf b6, Shelf c1) = await SaveShelvesAsync(factory);
        string variantId = await PlaceAsync(factory, "Hammock", new ShelfPlacement { ShelfId = b6.StoreEntryId, Levels = new List<int> { 2, 3 } }, new ShelfPlacement { ShelfId = c1.StoreEntryId });
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync($"/Products?search=ham&sort=status&variant={Uri.EscapeDataString(variantId)}");

        Assert.Contains("Hammock", page);
        Assert.Contains(">Levels 2, 3<", page);
        Assert.Contains(">Unplaced<", page);
        Assert.Contains(">Warehouse, floor 1<", page);
        Assert.Contains($"href=\"/Shelves/{b6.Id}\"", page);
        Assert.Contains($"href=\"/Shelves/{c1.Id}\"", page);
        Assert.Contains("href=\"/Products?search=ham&amp;sort=status\">Back</a>", page);
    }

    [Fact]
    public async Task GetProducts_VariantOnNoShelf_SaysNoShelf()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        await SaveShelvesAsync(factory);
        string variantId = factory.Store.AddVariant("Hammock");
        await ReloadCatalogAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync($"/Products?variant={Uri.EscapeDataString(variantId)}");

        Assert.Contains(">No shelf<", page);
    }

    [Fact]
    public async Task GetProducts_VariantNotInStore_SaysItNoLongerExists()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync($"/Products?variant={Uri.EscapeDataString("gid://shopify/ProductVariant/999")}");

        Assert.Contains("That variant no longer exists in the store.", page);
    }

    [Fact]
    public async Task GetProducts_EachResultLinksToItsVariant()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        await SaveShelvesAsync(factory);
        string variantId = factory.Store.AddVariant("Hammock");
        await ReloadCatalogAsync(factory);
        HttpClient client = await factory.CreateSignedInClientAsync(Roles.Auditor);

        string page = await client.GetStringAsync("/Products?search=ham");

        Assert.Contains($"href=\"/Products?search=ham&amp;variant={UrlEncoder.Default.Encode(variantId)}\"", page);
    }

    private static void AssertInOrder(string page, params string[] texts)
    {
        List<int> positions = texts.Select((string text) => page.IndexOf(text, StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, positions);
        Assert.Equal(positions.Order().ToList(), positions);
    }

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

    // This adds the variant, reloads the copy so it holds the variant, and puts it on the
    // shelves through the writer, which updates the copy.
    private static async Task<string> PlaceAsync(ShelverWebApplicationFactory factory, string productTitle, params ShelfPlacement[] shelves)
    {
        string variantId = factory.Store.AddVariant(productTitle);
        await ReloadCatalogAsync(factory);
        using IServiceScope scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<VariantShelfWriter>().ChangeShelvesAsync(new List<string> { variantId }, (StoreVariant variant) => shelves.ToList());
        return variantId;
    }
}
