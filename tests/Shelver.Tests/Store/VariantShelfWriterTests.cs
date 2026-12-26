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

using Microsoft.Extensions.Logging.Abstractions;
using Shelver.Store;

namespace Shelver.Tests.Store;

public class VariantShelfWriterTests : IDisposable
{
    private readonly TestDatabase _database = new TestDatabase();

    public void Dispose()
    {
        _database.Dispose();
    }

    private static VariantCatalog CreateCatalog(IStore store)
    {
        return new VariantCatalog(store, TimeProvider.System, NullLogger<VariantCatalog>.Instance);
    }

    [Fact]
    public async Task ChangeShelves_WritesShelfNamesAndLevelsInNameOrder()
    {
        FakeStore store = new FakeStore();
        string variantId = store.AddVariant("Hammer");
        _database.AddShelves(new Dictionary<string, string> { ["first"] = "C1", ["second"] = "b6" });
        VariantShelfWriter writer = new VariantShelfWriter(store, _database.CreateContext(), CreateCatalog(store));

        await writer.ChangeShelvesAsync(new List<string> { variantId }, (StoreVariant variant) => new List<ShelfPlacement> { new ShelfPlacement { ShelfId = "first", Levels = new List<int> { 3, 1 } }, new ShelfPlacement { ShelfId = "second" }, new ShelfPlacement { ShelfId = "unknown", Levels = new List<int> { 2 } } });

        Assert.Equal("b6, C1-1, C1-3", Assert.Single(await store.GetVariantsAsync(new List<string> { variantId })).LocationText);
    }

    [Fact]
    public async Task ChangeShelves_NoShelvesLeft_ClearsTheText()
    {
        FakeStore store = new FakeStore();
        string variantId = store.AddVariant("Hammer");
        _database.AddShelves(new Dictionary<string, string> { ["first"] = "C1" });
        VariantShelfWriter writer = new VariantShelfWriter(store, _database.CreateContext(), CreateCatalog(store));
        await writer.ChangeShelvesAsync(new List<string> { variantId }, (StoreVariant variant) => new List<ShelfPlacement> { new ShelfPlacement { ShelfId = "first" } });

        await writer.ChangeShelvesAsync(new List<string> { variantId }, (StoreVariant variant) => new List<ShelfPlacement>());

        Assert.Equal("", Assert.Single(await store.GetVariantsAsync(new List<string> { variantId })).LocationText);
    }
    [Fact]
    public async Task ChangeShelves_AddShelf_KeepsExistingShelves()
    {
        FakeStore store = new FakeStore();
        string variantId = store.AddVariant("Hammer");
        VariantShelfWriter writer = new VariantShelfWriter(store, _database.CreateContext(), CreateCatalog(store));
        await writer.ChangeShelvesAsync(new List<string> { variantId }, (StoreVariant variant) => variant.Shelves.Append(new ShelfPlacement { ShelfId = "first" }).ToList());

        await writer.ChangeShelvesAsync(new List<string> { variantId }, (StoreVariant variant) => variant.Shelves.Append(new ShelfPlacement { ShelfId = "second" }).ToList());

        Assert.Equal(new List<string> { "first", "second" }, Assert.Single(await store.GetVariantsAsync(new List<string> { variantId })).Shelves.Select((ShelfPlacement shelf) => shelf.ShelfId));
    }

    [Fact]
    public async Task ChangeShelves_TwoAtOnce_KeepsBothChanges()
    {
        FakeStore store = new FakeStore();
        string variantId = store.AddVariant("Hammer");
        VariantShelfWriter firstWriter = new VariantShelfWriter(new ControlledStore(store) { ReadDelay = TimeSpan.FromMilliseconds(100) }, _database.CreateContext(), CreateCatalog(store));
        VariantShelfWriter secondWriter = new VariantShelfWriter(new ControlledStore(store) { ReadDelay = TimeSpan.FromMilliseconds(300) }, _database.CreateContext(), CreateCatalog(store));

        await Task.WhenAll(firstWriter.ChangeShelvesAsync(new List<string> { variantId }, (StoreVariant variant) => variant.Shelves.Append(new ShelfPlacement { ShelfId = "first" }).ToList()), secondWriter.ChangeShelvesAsync(new List<string> { variantId }, (StoreVariant variant) => variant.Shelves.Append(new ShelfPlacement { ShelfId = "second" }).ToList()));

        Assert.Equal(new List<string> { "first", "second" }, Assert.Single(await store.GetVariantsAsync(new List<string> { variantId })).Shelves.Select((ShelfPlacement shelf) => shelf.ShelfId));
    }

    [Fact]
    public async Task ChangeShelves_SecondGroupFails_ReportsWhichVariantsWereWritten()
    {
        FakeStore store = new FakeStore();
        List<string> variantIds = Enumerable.Range(1, IStore.MaxVariantsPerWrite + 5).Select((int number) => store.AddVariant($"Product {number}")).ToList();
        VariantShelfWriter writer = new VariantShelfWriter(new ControlledStore(store) { FailingWriteNumber = 2 }, _database.CreateContext(), CreateCatalog(store));

        ShelfChangeResult result = await writer.ChangeShelvesAsync(variantIds, (StoreVariant variant) => new List<ShelfPlacement> { new ShelfPlacement { ShelfId = "shelf" } });

        Assert.Equal(variantIds.Take(IStore.MaxVariantsPerWrite), result.WrittenVariantIds);
        Assert.Equal(variantIds.Skip(IStore.MaxVariantsPerWrite), result.NotWrittenVariantIds);
        Assert.Equal(5, (await store.GetVariantsWithNoShelfAsync()).Count);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public async Task ChangeShelves_VariantNoLongerExists_ReportsItAsNotWritten()
    {
        FakeStore store = new FakeStore();
        string variantId = store.AddVariant("Hammer");
        VariantShelfWriter writer = new VariantShelfWriter(store, _database.CreateContext(), CreateCatalog(store));

        ShelfChangeResult result = await writer.ChangeShelvesAsync(new List<string> { variantId, "gid://shopify/ProductVariant/999" }, (StoreVariant variant) => new List<ShelfPlacement> { new ShelfPlacement { ShelfId = "shelf" } });

        Assert.Equal(new List<string> { variantId }, result.WrittenVariantIds);
        Assert.Equal(new List<string> { "gid://shopify/ProductVariant/999" }, result.NotWrittenVariantIds);
        Assert.Equal(new List<string> { "gid://shopify/ProductVariant/999" }, result.MissingVariantIds);
    }

    [Fact]
    public async Task ChangeShelves_UpdatesTheSearchCopy()
    {
        FakeStore store = new FakeStore();
        string variantId = store.AddVariant("Hammer");
        _database.AddShelves(new Dictionary<string, string> { ["first"] = "C1" });
        VariantCatalog catalog = CreateCatalog(store);
        await catalog.LoadAsync();
        VariantShelfWriter writer = new VariantShelfWriter(store, _database.CreateContext(), catalog);

        await writer.ChangeShelvesAsync(new List<string> { variantId }, (StoreVariant variant) => new List<ShelfPlacement> { new ShelfPlacement { ShelfId = "first" } });

        StoreVariant found = Assert.Single(await catalog.SearchAsync("hammer"));
        Assert.Equal(("first", "C1"), (Assert.Single(found.Shelves).ShelfId, found.LocationText));
    }
}

// This wraps a store to pause after each read, so two writes can overlap, or to fail one write
// the way Shopify refuses a change.
public class ControlledStore : IStore
{
    private readonly IStore _store;
    private int _writeCount;

    public ControlledStore(IStore store)
    {
        _store = store;
    }

    public TimeSpan ReadDelay { get; set; } = TimeSpan.Zero;

    // This counts from 1. Zero means no write fails.
    public int FailingWriteNumber { get; set; }

    public async Task<List<StoreVariant>> GetVariantsAsync(List<string> variantIds)
    {
        List<StoreVariant> variants = await _store.GetVariantsAsync(variantIds);
        await Task.Delay(ReadDelay);
        return variants;
    }

    public Task SetVariantShelvesAsync(List<VariantShelves> changes)
    {
        _writeCount++;
        if (_writeCount == FailingWriteNumber)
        {
            throw new InvalidOperationException("The store refused the change.");
        }
        return _store.SetVariantShelvesAsync(changes);
    }

    public Task CreateDefinitionsAsync() => _store.CreateDefinitionsAsync();
    public Task<List<StoreVariant>> GetAllVariantsAsync() => _store.GetAllVariantsAsync();
    public Task<List<StoreVariant>> GetVariantsChangedSinceAsync(DateTimeOffset since) => _store.GetVariantsChangedSinceAsync(since);
    public Task<int> CountVariantsAsync() => _store.CountVariantsAsync();
    public Task<List<StoreVariant>> GetVariantsOnShelfAsync(string shelfId) => _store.GetVariantsOnShelfAsync(shelfId);
    public Task<List<StoreVariant>> GetVariantsWithNoShelfAsync() => _store.GetVariantsWithNoShelfAsync();
    public Task<string> CreateShelfAsync(ShelfEntry entry) => _store.CreateShelfAsync(entry);
    public Task UpdateShelvesAsync(List<ShelfEntry> entries) => _store.UpdateShelvesAsync(entries);
    public Task DeleteShelfAsync(string shelfId) => _store.DeleteShelfAsync(shelfId);
}
