/***********************************************************************************************
*
*   LocalStoreTests.cs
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

using Microsoft.Extensions.DependencyInjection;
using Shelver.Store;
using Shelver.Tests.Integration;

namespace Shelver.Tests.Store;

public class LocalStoreTests
{
    [Theory]
    [InlineData("hammer")]
    [InlineData("large")]
    [InlineData("hm-01")]
    public async Task SearchVariants_TextInTitleOrSku_FindsVariantIgnoringCase(string text)
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        await AddVariantAsync(factory, "Hammer", "Large", "HM-01");
        await AddVariantAsync(factory, "Wrench", "Small", "WR-01");
        using IServiceScope scope = factory.Services.CreateScope();
        IStore store = scope.ServiceProvider.GetRequiredService<IStore>();

        List<StoreVariant> variants = await store.SearchVariantsAsync(text);

        Assert.Equal("Hammer", Assert.Single(variants).ProductTitle);
    }

    [Fact]
    public async Task SetVariantShelves_TwoShelves_VariantIsOnBoth()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        string variantId = await AddVariantAsync(factory, "Hammer", "Large", "HM-01");
        using IServiceScope scope = factory.Services.CreateScope();
        IStore store = scope.ServiceProvider.GetRequiredService<IStore>();
        string firstShelfId = await store.CreateShelfAsync(new ShelfEntry { Room = "A", Position = 1 });
        string secondShelfId = await store.CreateShelfAsync(new ShelfEntry { Room = "A", Position = 2 });

        await store.SetVariantShelvesAsync(new List<VariantShelves> { new VariantShelves { VariantId = variantId, ShelfIds = new List<string> { firstShelfId, secondShelfId } } });

        Assert.Equal(variantId, Assert.Single(await store.GetVariantsOnShelfAsync(firstShelfId)).Id);
        Assert.Equal(variantId, Assert.Single(await store.GetVariantsOnShelfAsync(secondShelfId)).Id);
        Assert.Equal(new List<string> { firstShelfId, secondShelfId }, Assert.Single(await store.GetVariantsAsync(new List<string> { variantId })).ShelfIds);
    }

    [Fact]
    public async Task SetVariantShelves_EmptyList_RemovesVariantFromShelf()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        string variantId = await AddVariantAsync(factory, "Hammer", "Large", "HM-01");
        using IServiceScope scope = factory.Services.CreateScope();
        IStore store = scope.ServiceProvider.GetRequiredService<IStore>();
        string shelfId = await store.CreateShelfAsync(new ShelfEntry { Room = "A", Position = 1 });
        await store.SetVariantShelvesAsync(new List<VariantShelves> { new VariantShelves { VariantId = variantId, ShelfIds = new List<string> { shelfId } } });

        await store.SetVariantShelvesAsync(new List<VariantShelves> { new VariantShelves { VariantId = variantId, ShelfIds = new List<string>() } });

        Assert.Empty(await store.GetVariantsOnShelfAsync(shelfId));
    }

    [Fact]
    public async Task SetVariantShelves_UnknownShelf_ChangesNothing()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        string firstVariantId = await AddVariantAsync(factory, "Hammer", "Large", "HM-01");
        string secondVariantId = await AddVariantAsync(factory, "Wrench", "Small", "WR-01");
        using IServiceScope scope = factory.Services.CreateScope();
        IStore store = scope.ServiceProvider.GetRequiredService<IStore>();
        string shelfId = await store.CreateShelfAsync(new ShelfEntry { Room = "A", Position = 1 });
        List<VariantShelves> changes = new List<VariantShelves>
        {
            new VariantShelves { VariantId = firstVariantId, ShelfIds = new List<string> { shelfId } },
            new VariantShelves { VariantId = secondVariantId, ShelfIds = new List<string> { "gid://shopify/Metaobject/999" } }
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SetVariantShelvesAsync(changes));

        using IServiceScope checkScope = factory.Services.CreateScope();
        Assert.Empty(await checkScope.ServiceProvider.GetRequiredService<IStore>().GetVariantsOnShelfAsync(shelfId));
    }

    [Fact]
    public async Task GetVariantsWithNoShelf_OneVariantPlaced_ReturnsOnlyTheOther()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        string placedVariantId = await AddVariantAsync(factory, "Hammer", "Large", "HM-01");
        string unplacedVariantId = await AddVariantAsync(factory, "Wrench", "Small", "WR-01");
        using IServiceScope scope = factory.Services.CreateScope();
        IStore store = scope.ServiceProvider.GetRequiredService<IStore>();
        string shelfId = await store.CreateShelfAsync(new ShelfEntry { Room = "A", Position = 1 });
        await store.SetVariantShelvesAsync(new List<VariantShelves> { new VariantShelves { VariantId = placedVariantId, ShelfIds = new List<string> { shelfId } } });

        List<StoreVariant> variants = await store.GetVariantsWithNoShelfAsync();

        Assert.Equal(unplacedVariantId, Assert.Single(variants).Id);
    }

    [Fact]
    public async Task UpdateShelves_NewRoomAndPosition_KeepsVariantsOnShelf()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        string variantId = await AddVariantAsync(factory, "Hammer", "Large", "HM-01");
        using IServiceScope scope = factory.Services.CreateScope();
        IStore store = scope.ServiceProvider.GetRequiredService<IStore>();
        string shelfId = await store.CreateShelfAsync(new ShelfEntry { Room = "A", Position = 1 });
        await store.SetVariantShelvesAsync(new List<VariantShelves> { new VariantShelves { VariantId = variantId, ShelfIds = new List<string> { shelfId } } });

        await store.UpdateShelvesAsync(new List<ShelfEntry> { new ShelfEntry { Id = shelfId, Room = "B", Position = 7 } });

        Assert.Equal(variantId, Assert.Single(await store.GetVariantsOnShelfAsync(shelfId)).Id);
    }

    [Fact]
    public async Task DeleteShelf_VariantOnShelf_RemovesShelfFromVariant()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        string variantId = await AddVariantAsync(factory, "Hammer", "Large", "HM-01");
        using IServiceScope scope = factory.Services.CreateScope();
        IStore store = scope.ServiceProvider.GetRequiredService<IStore>();
        string shelfId = await store.CreateShelfAsync(new ShelfEntry { Room = "A", Position = 1 });
        await store.SetVariantShelvesAsync(new List<VariantShelves> { new VariantShelves { VariantId = variantId, ShelfIds = new List<string> { shelfId } } });

        await store.DeleteShelfAsync(shelfId);

        Assert.Empty(Assert.Single(await store.GetVariantsAsync(new List<string> { variantId })).ShelfIds);
    }

    [Fact]
    public async Task GetVariants_IdFromAnotherType_Throws()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        using IServiceScope scope = factory.Services.CreateScope();
        IStore store = scope.ServiceProvider.GetRequiredService<IStore>();

        await Assert.ThrowsAsync<ArgumentException>(() => store.GetVariantsAsync(new List<string> { "gid://shopify/Metaobject/1" }));
    }

    // This adds a variant directly to the local tables and returns its store ID.
    public static async Task<string> AddVariantAsync(ShelverWebApplicationFactory factory, string productTitle, string variantTitle, string sku)
    {
        LocalVariant variant = new LocalVariant { ProductTitle = productTitle, VariantTitle = variantTitle, Sku = sku, TotalQuantity = 1 };
        await factory.AddAsync(variant);
        return LocalStore.VariantId(variant.Id);
    }
}
