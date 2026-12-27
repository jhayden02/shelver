/***********************************************************************************************
*
*   FakeStore.cs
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

using Shelver.Store;

namespace Shelver.Tests.Store;

// This stands in for Shopify in tests, keeping variants and shelves in memory. Each method
// holds a lock for its whole run, so a write replaces a variant's list completely, as Shopify
// does.
public class FakeStore : IStore
{
    private readonly object _lock = new object();
    private readonly List<StoreVariant> _variants = new List<StoreVariant>();
    private readonly List<ShelfEntry> _shelves = new List<ShelfEntry>();
    private readonly Dictionary<string, DateTimeOffset> _changedAtById = new Dictionary<string, DateTimeOffset>();
    private int _nextId = 1;

    // When set, every shelf entry change is refused with this message, the way Shopify refuses
    // a change.
    public string? RefuseShelfChangesWith { get; set; }

    // This returns copies of the shelf entries, so tests can check them.
    public List<ShelfEntry> GetShelfEntries()
    {
        lock (_lock)
        {
            return _shelves.Select((ShelfEntry shelf) => new ShelfEntry { Id = shelf.Id, Name = shelf.Name, LevelCount = shelf.LevelCount }).ToList();
        }
    }

    public string AddVariant(string productTitle, string variantTitle = "Default Title", string sku = "")
    {
        lock (_lock)
        {
            int id = _nextId++;
            StoreVariant variant = new StoreVariant { Id = $"gid://shopify/ProductVariant/{id}", ProductTitle = productTitle, VariantAdminUrl = $"https://example.myshopify.com/admin/products/{id}/variants/{id}", VariantTitle = variantTitle, Sku = sku };
            _variants.Add(variant);
            _changedAtById[variant.Id] = DateTimeOffset.UtcNow;
            return variant.Id;
        }
    }

    public void RenameProduct(string variantId, string productTitle)
    {
        lock (_lock)
        {
            _variants.Single((StoreVariant variant) => variant.Id == variantId).ProductTitle = productTitle;
            _changedAtById[variantId] = DateTimeOffset.UtcNow;
        }
    }

    public void DeleteVariant(string variantId)
    {
        lock (_lock)
        {
            _variants.RemoveAll((StoreVariant variant) => variant.Id == variantId);
        }
    }

    public Task CreateDefinitionsAsync()
    {
        return Task.CompletedTask;
    }

    public Task<List<StoreVariant>> GetAllVariantsAsync()
    {
        lock (_lock)
        {
            return Task.FromResult(_variants.Select(Copy).ToList());
        }
    }

    public Task<List<StoreVariant>> GetVariantsChangedSinceAsync(DateTimeOffset since)
    {
        lock (_lock)
        {
            return Task.FromResult(_variants.Where((StoreVariant variant) => _changedAtById[variant.Id] > since).Select(Copy).ToList());
        }
    }

    public Task<int> CountVariantsAsync()
    {
        lock (_lock)
        {
            return Task.FromResult(_variants.Count);
        }
    }

    public Task<List<StoreVariant>> GetVariantsAsync(List<string> variantIds)
    {
        lock (_lock)
        {
            return Task.FromResult(_variants.Where((StoreVariant variant) => variantIds.Contains(variant.Id)).Select(Copy).ToList());
        }
    }

    public Task<List<StoreVariant>> GetVariantsOnShelfAsync(string shelfId)
    {
        lock (_lock)
        {
            return Task.FromResult(_variants.Where((StoreVariant variant) => variant.Shelves.Any((ShelfPlacement shelf) => shelf.ShelfId == shelfId)).Select(Copy).ToList());
        }
    }

    public Task<List<StoreVariant>> GetVariantsWithNoShelfAsync()
    {
        lock (_lock)
        {
            return Task.FromResult(_variants.Where((StoreVariant variant) => variant.Shelves.Count == 0).Select(Copy).ToList());
        }
    }

    public Task SetVariantShelvesAsync(List<VariantShelves> changes)
    {
        lock (_lock)
        {
            foreach (VariantShelves change in changes)
            {
                StoreVariant variant = _variants.Single((StoreVariant candidate) => candidate.Id == change.VariantId);
                variant.Shelves = ShelfPlacement.MergeByShelf(change.Shelves);
                variant.LocationText = change.LocationText;
            }
            return Task.CompletedTask;
        }
    }

    public Task<string> CreateShelfAsync(ShelfEntry entry)
    {
        lock (_lock)
        {
            ThrowIfRefusing();
            string id = $"gid://shopify/Metaobject/{_nextId++}";
            _shelves.Add(new ShelfEntry { Id = id, Name = entry.Name, LevelCount = entry.LevelCount });
            return Task.FromResult(id);
        }
    }

    public Task UpdateShelvesAsync(List<ShelfEntry> entries)
    {
        lock (_lock)
        {
            ThrowIfRefusing();
            foreach (ShelfEntry entry in entries)
            {
                ShelfEntry shelf = _shelves.Single((ShelfEntry candidate) => candidate.Id == entry.Id);
                shelf.Name = entry.Name;
                shelf.LevelCount = entry.LevelCount;
            }
            return Task.CompletedTask;
        }
    }

    // Shopify removes a deleted entry from every location field, so this does too.
    public Task DeleteShelfAsync(string shelfId)
    {
        lock (_lock)
        {
            ThrowIfRefusing();
            _shelves.RemoveAll((ShelfEntry shelf) => shelf.Id == shelfId);
            foreach (StoreVariant variant in _variants)
            {
                variant.Shelves.RemoveAll((ShelfPlacement shelf) => shelf.ShelfId == shelfId);
            }
            return Task.CompletedTask;
        }
    }

    private void ThrowIfRefusing()
    {
        if (RefuseShelfChangesWith != null)
        {
            throw new InvalidOperationException(RefuseShelfChangesWith);
        }
    }

    // Callers get copies, so changing a returned list cannot change the store without a write.
    private static StoreVariant Copy(StoreVariant variant)
    {
        return new StoreVariant { Id = variant.Id, ProductTitle = variant.ProductTitle, VariantAdminUrl = variant.VariantAdminUrl, VariantTitle = variant.VariantTitle, Sku = variant.Sku, ImageUrl = variant.ImageUrl, TotalQuantity = variant.TotalQuantity, Shelves = variant.Shelves.Select((ShelfPlacement shelf) => new ShelfPlacement { ShelfId = shelf.ShelfId, Levels = shelf.Levels.ToList() }).ToList(), LocationText = variant.LocationText };
    }
}
