/***********************************************************************************************
*
*   ShopifyStoreTests.cs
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

using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Shelver.Store;

namespace Shelver.Tests.Store;

// These run against the store named in the app's user secrets, and are skipped when none is
// set, as in CI. They refuse to run against a store that is not a development store, so a live
// store is never changed. Every entry they create is deleted before they finish.
public class ShopifyStoreTests
{
    [SkippableFact]
    public async Task ShelfLifecycle_DevelopmentStore_WritesAndReadsLocationsLevelsAndText()
    {
        ShopifyStore store = await CreateStoreAsync();
        await store.CreateDefinitionsAsync();
        StoreVariant variant = (await store.GetVariantsWithNoShelfAsync()).First();
        string shelfId = await store.CreateShelfAsync(new ShelfEntry { Name = "Test", LevelCount = 3 });
        string unplacedShelfId = await store.CreateShelfAsync(new ShelfEntry { Name = "Test unplaced", LevelCount = 1 });
        List<string> shelfIdsToDelete = new List<string> { shelfId, unplacedShelfId };
        try
        {
            await store.SetVariantShelvesAsync(new List<VariantShelves> { new VariantShelves { VariantId = variant.Id, Shelves = new List<ShelfPlacement> { new ShelfPlacement { ShelfId = shelfId, Levels = new List<int> { 3, 1 } }, new ShelfPlacement { ShelfId = unplacedShelfId } }, LocationText = "Test, Test unplaced" } });

            Assert.Contains(variant.Id, (await store.GetVariantsOnShelfAsync(shelfId)).Select((StoreVariant onShelf) => onShelf.Id));
            StoreVariant written = Assert.Single(await store.GetVariantsAsync(new List<string> { variant.Id }));
            Assert.Equal("Test, Test unplaced", written.LocationText);
            Assert.Matches(@"^https://[a-z0-9-]+\.myshopify\.com/admin/products/[0-9]+/variants/" + variant.Id[(variant.Id.LastIndexOf('/') + 1)..] + "$", written.VariantAdminUrl);
            List<ShelfPlacement> shelves = written.Shelves;
            Assert.Equal(new List<string> { shelfId, unplacedShelfId }, shelves.Select((ShelfPlacement shelf) => shelf.ShelfId));
            Assert.Equal(new List<int> { 1, 3 }, shelves[0].Levels);
            Assert.Empty(shelves[1].Levels);
            Assert.DoesNotContain(variant.Id, (await store.GetVariantsWithNoShelfAsync()).Select((StoreVariant unplaced) => unplaced.Id));

            await store.UpdateShelvesAsync(new List<ShelfEntry> { new ShelfEntry { Id = shelfId, Name = "Test renamed", LevelCount = 4 } });
            Assert.Contains(variant.Id, (await store.GetVariantsOnShelfAsync(shelfId)).Select((StoreVariant onShelf) => onShelf.Id));

            await store.DeleteShelfAsync(shelfId);
            shelfIdsToDelete.Remove(shelfId);
            Assert.Equal(new List<string> { unplacedShelfId }, Assert.Single(await store.GetVariantsAsync(new List<string> { variant.Id })).Shelves.Select((ShelfPlacement shelf) => shelf.ShelfId));
        }
        finally
        {
            foreach (string shelfIdToDelete in shelfIdsToDelete)
            {
                await store.DeleteShelfAsync(shelfIdToDelete);
            }
            await store.SetVariantShelvesAsync(new List<VariantShelves> { new VariantShelves { VariantId = variant.Id } });
        }
        Assert.Equal("", Assert.Single(await store.GetVariantsAsync(new List<string> { variant.Id })).LocationText);
    }

    [SkippableFact]
    public async Task CountVariants_MatchesEveryVariantRead()
    {
        ShopifyStore store = await CreateStoreAsync();

        Assert.Equal((await store.GetAllVariantsAsync()).Count, await store.CountVariantsAsync());
    }

    // Every variant and product changed since 2000, which is all of them, returns every variant
    // once, through both the variant and the product searches. None changed after tomorrow.
    [SkippableFact]
    public async Task GetVariantsChangedSince_ReturnsOnlyVariantsChangedAfterTheTime()
    {
        ShopifyStore store = await CreateStoreAsync();
        List<string> allIds = (await store.GetAllVariantsAsync()).Select((StoreVariant variant) => variant.Id).Order().ToList();

        List<string> changedIds = (await store.GetVariantsChangedSinceAsync(new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero))).Select((StoreVariant variant) => variant.Id).Order().ToList();

        Assert.Equal(allIds, changedIds);
        Assert.Empty(await store.GetVariantsChangedSinceAsync(DateTimeOffset.UtcNow.AddDays(1)));
    }

    private static async Task<ShopifyStore> CreateStoreAsync()
    {
        IConfiguration configuration = new ConfigurationBuilder().AddUserSecrets<Program>().AddEnvironmentVariables().Build();
        ShopifySettings settings = configuration.GetSection(ShopifySettings.SectionName).Get<ShopifySettings>() ?? new ShopifySettings();
        Skip.IfNot(settings.IsComplete(), "No store is set in user secrets.");
        ShopifyClient client = new ShopifyClient(settings, TimeProvider.System);
        JsonElement data = await client.SendAsync("query { shop { plan { partnerDevelopment } } }", new Dictionary<string, object?>());
        Assert.True(data.GetProperty("shop").GetProperty("plan").GetProperty("partnerDevelopment").GetBoolean(), $"{settings.Domain} is not a development store, so these tests will not run against it.");
        return new ShopifyStore(client);
    }
}
