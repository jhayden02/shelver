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
    public async Task ShelfLifecycle_DevelopmentStore_WritesAndReadsLocations()
    {
        ShopifyStore store = await CreateStoreAsync();
        await store.CreateDefinitionsAsync();
        StoreVariant variant = (await store.GetVariantsWithNoShelfAsync()).First();
        string shelfId = await store.CreateShelfAsync(new ShelfEntry { Room = "Test", Position = 1 });
        bool isShelfDeleted = false;
        try
        {
            await store.SetVariantShelvesAsync(new List<VariantShelves> { new VariantShelves { VariantId = variant.Id, ShelfIds = new List<string> { shelfId } } });

            Assert.Contains(variant.Id, (await store.GetVariantsOnShelfAsync(shelfId)).Select((StoreVariant onShelf) => onShelf.Id));
            Assert.Equal(new List<string> { shelfId }, Assert.Single(await store.GetVariantsAsync(new List<string> { variant.Id })).ShelfIds);
            Assert.DoesNotContain(variant.Id, (await store.GetVariantsWithNoShelfAsync()).Select((StoreVariant unplaced) => unplaced.Id));

            await store.UpdateShelvesAsync(new List<ShelfEntry> { new ShelfEntry { Id = shelfId, Room = "Test", Position = 2 } });
            Assert.Contains(variant.Id, (await store.GetVariantsOnShelfAsync(shelfId)).Select((StoreVariant onShelf) => onShelf.Id));

            await store.DeleteShelfAsync(shelfId);
            isShelfDeleted = true;
            Assert.Empty(Assert.Single(await store.GetVariantsAsync(new List<string> { variant.Id })).ShelfIds);
        }
        finally
        {
            if (!isShelfDeleted)
            {
                await store.DeleteShelfAsync(shelfId);
            }
            await store.SetVariantShelvesAsync(new List<VariantShelves> { new VariantShelves { VariantId = variant.Id, ShelfIds = new List<string>() } });
        }
    }

    [SkippableFact]
    public async Task SearchVariants_ProductTitle_FindsVariant()
    {
        ShopifyStore store = await CreateStoreAsync();
        StoreVariant variant = (await store.GetVariantsWithNoShelfAsync()).First();

        List<StoreVariant> variants = await store.SearchVariantsAsync(variant.ProductTitle);

        Assert.Contains(variant.Id, variants.Select((StoreVariant found) => found.Id));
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
