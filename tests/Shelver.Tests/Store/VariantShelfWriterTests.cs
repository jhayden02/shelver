/***********************************************************************************************
*
*   VariantShelfWriterTests.cs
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

public class VariantShelfWriterTests
{
    [Fact]
    public async Task ChangeShelves_AddShelf_KeepsExistingShelves()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        string variantId = await LocalStoreTests.AddVariantAsync(factory, "Hammer", "Large", "HM-01");
        using IServiceScope scope = factory.Services.CreateScope();
        IStore store = scope.ServiceProvider.GetRequiredService<IStore>();
        VariantShelfWriter writer = scope.ServiceProvider.GetRequiredService<VariantShelfWriter>();
        string firstShelfId = await store.CreateShelfAsync(new ShelfEntry { Room = "A", Position = 1 });
        string secondShelfId = await store.CreateShelfAsync(new ShelfEntry { Room = "A", Position = 2 });
        await writer.ChangeShelvesAsync(new List<string> { variantId }, (List<string> shelfIds) => shelfIds.Append(firstShelfId).ToList());

        await writer.ChangeShelvesAsync(new List<string> { variantId }, (List<string> shelfIds) => shelfIds.Append(secondShelfId).ToList());

        Assert.Equal(new List<string> { firstShelfId, secondShelfId }, Assert.Single(await store.GetVariantsAsync(new List<string> { variantId })).ShelfIds);
    }

    [Fact]
    public async Task ChangeShelves_TwoAtOnce_KeepsBothChanges()
    {
        using ShelverWebApplicationFactory factory = new ShelverWebApplicationFactory();
        string variantId = await LocalStoreTests.AddVariantAsync(factory, "Hammer", "Large", "HM-01");
        using IServiceScope firstScope = factory.Services.CreateScope();
        using IServiceScope secondScope = factory.Services.CreateScope();
        IStore store = firstScope.ServiceProvider.GetRequiredService<IStore>();
        string firstShelfId = await store.CreateShelfAsync(new ShelfEntry { Room = "A", Position = 1 });
        string secondShelfId = await store.CreateShelfAsync(new ShelfEntry { Room = "A", Position = 2 });
        VariantShelfWriter firstWriter = new VariantShelfWriter(new SlowReadStore(store, TimeSpan.FromMilliseconds(100)));
        VariantShelfWriter secondWriter = new VariantShelfWriter(new SlowReadStore(secondScope.ServiceProvider.GetRequiredService<IStore>(), TimeSpan.FromMilliseconds(300)));

        await Task.WhenAll(firstWriter.ChangeShelvesAsync(new List<string> { variantId }, (List<string> shelfIds) => shelfIds.Append(firstShelfId).ToList()), secondWriter.ChangeShelvesAsync(new List<string> { variantId }, (List<string> shelfIds) => shelfIds.Append(secondShelfId).ToList()));

        using IServiceScope checkScope = factory.Services.CreateScope();
        List<StoreVariant> variants = await checkScope.ServiceProvider.GetRequiredService<IStore>().GetVariantsAsync(new List<string> { variantId });
        Assert.Equal(new List<string> { firstShelfId, secondShelfId }, Assert.Single(variants).ShelfIds);
    }
}

// The local store finishes each read before returning, so two writes could never overlap in a
// test. This pauses after every read, giving the other write time to start. Each writer pauses
// for a different time, so their writes reach the database one after the other.
public class SlowReadStore : IStore
{
    private readonly IStore _store;
    private readonly TimeSpan _delay;

    public SlowReadStore(IStore store, TimeSpan delay)
    {
        _store = store;
        _delay = delay;
    }

    public async Task<List<StoreVariant>> GetVariantsAsync(List<string> variantIds)
    {
        List<StoreVariant> variants = await _store.GetVariantsAsync(variantIds);
        await Task.Delay(_delay);
        return variants;
    }

    public Task CreateDefinitionsAsync() => _store.CreateDefinitionsAsync();
    public Task<List<StoreVariant>> SearchVariantsAsync(string text) => _store.SearchVariantsAsync(text);
    public Task<List<StoreVariant>> GetVariantsOnShelfAsync(string shelfId) => _store.GetVariantsOnShelfAsync(shelfId);
    public Task<List<StoreVariant>> GetVariantsWithNoShelfAsync() => _store.GetVariantsWithNoShelfAsync();
    public Task SetVariantShelvesAsync(List<VariantShelves> changes) => _store.SetVariantShelvesAsync(changes);
    public Task<string> CreateShelfAsync(ShelfEntry entry) => _store.CreateShelfAsync(entry);
    public Task UpdateShelvesAsync(List<ShelfEntry> entries) => _store.UpdateShelvesAsync(entries);
    public Task DeleteShelfAsync(string shelfId) => _store.DeleteShelfAsync(shelfId);
}
