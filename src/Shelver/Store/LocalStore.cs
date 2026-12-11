/***********************************************************************************************
*
*   LocalStore.cs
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

using Microsoft.EntityFrameworkCore;
using Shelver.Data;

namespace Shelver.Store;

// This keeps variants and Shelf entries in shelver's own database. It formats its IDs the way
// Shopify does, so nothing else needs to know which implementation is in use.
public class LocalStore : IStore
{
    private const string VariantIdPrefix = "gid://shopify/ProductVariant/";
    private const string ShelfIdPrefix = "gid://shopify/Metaobject/";

    private readonly ShelverDbContext _database;

    public LocalStore(ShelverDbContext database)
    {
        _database = database;
    }

    // The local tables are created by migrations, so there is nothing to create here.
    public Task CreateDefinitionsAsync()
    {
        return Task.CompletedTask;
    }

    public async Task<List<StoreVariant>> SearchVariantsAsync(string text)
    {
        string loweredText = text.ToLower();
        List<LocalVariant> variants = await VariantsWithShelves().Where((LocalVariant variant) => variant.ProductTitle.ToLower().Contains(loweredText) || variant.VariantTitle.ToLower().Contains(loweredText) || variant.Sku.ToLower().Contains(loweredText)).ToListAsync();
        return variants.Select(ToStoreVariant).ToList();
    }

    public async Task<List<StoreVariant>> GetVariantsAsync(List<string> variantIds)
    {
        List<int> localIds = variantIds.Select((string variantId) => ParseId(variantId, VariantIdPrefix)).ToList();
        List<LocalVariant> variants = await VariantsWithShelves().Where((LocalVariant variant) => localIds.Contains(variant.Id)).ToListAsync();
        return variants.Select(ToStoreVariant).ToList();
    }

    public async Task<List<StoreVariant>> GetVariantsOnShelfAsync(string shelfId)
    {
        int localShelfId = ParseId(shelfId, ShelfIdPrefix);
        List<LocalVariant> variants = await VariantsWithShelves().Where((LocalVariant variant) => variant.Shelves.Any((LocalShelf shelf) => shelf.Id == localShelfId)).ToListAsync();
        return variants.Select(ToStoreVariant).ToList();
    }

    public async Task<List<StoreVariant>> GetVariantsWithNoShelfAsync()
    {
        List<LocalVariant> variants = await VariantsWithShelves().Where((LocalVariant variant) => !variant.Shelves.Any()).ToListAsync();
        return variants.Select(ToStoreVariant).ToList();
    }

    // Every change is saved in one transaction, so either all variants are written or none are.
    public async Task SetVariantShelvesAsync(List<VariantShelves> changes)
    {
        foreach (VariantShelves change in changes)
        {
            int localVariantId = ParseId(change.VariantId, VariantIdPrefix);
            LocalVariant variant = await _database.LocalVariants.Include((LocalVariant candidate) => candidate.Shelves).SingleOrDefaultAsync((LocalVariant candidate) => candidate.Id == localVariantId) ?? throw new InvalidOperationException($"No variant has the ID {change.VariantId}.");
            variant.Shelves.Clear();
            foreach (string shelfId in change.ShelfIds.Distinct())
            {
                variant.Shelves.Add(await FindShelfAsync(shelfId));
            }
        }
        await _database.SaveChangesAsync();
    }

    public async Task<string> CreateShelfAsync(ShelfEntry entry)
    {
        LocalShelf shelf = new LocalShelf { Room = entry.Room, Position = entry.Position };
        _database.LocalShelves.Add(shelf);
        await _database.SaveChangesAsync();
        return ShelfIdPrefix + shelf.Id;
    }

    public async Task UpdateShelvesAsync(List<ShelfEntry> entries)
    {
        foreach (ShelfEntry entry in entries)
        {
            LocalShelf shelf = await FindShelfAsync(entry.Id);
            shelf.Room = entry.Room;
            shelf.Position = entry.Position;
        }
        await _database.SaveChangesAsync();
    }

    // Deleting a shelf also removes it from every variant's location field.
    public async Task DeleteShelfAsync(string shelfId)
    {
        _database.LocalShelves.Remove(await FindShelfAsync(shelfId));
        await _database.SaveChangesAsync();
    }

    // Reads are not tracked, so a later write loads the variant's current shelves from the
    // database and replaces them all, as Shopify does, instead of comparing against an old read.
    private IQueryable<LocalVariant> VariantsWithShelves()
    {
        return _database.LocalVariants.AsNoTracking().Include((LocalVariant variant) => variant.Shelves);
    }

    private async Task<LocalShelf> FindShelfAsync(string shelfId)
    {
        int localShelfId = ParseId(shelfId, ShelfIdPrefix);
        return await _database.LocalShelves.FindAsync(localShelfId) ?? throw new InvalidOperationException($"No shelf has the ID {shelfId}.");
    }

    public static string VariantId(int localId)
    {
        return VariantIdPrefix + localId;
    }

    private static int ParseId(string id, string prefix)
    {
        if (!id.StartsWith(prefix) || !int.TryParse(id.AsSpan(prefix.Length), out int localId))
        {
            throw new ArgumentException($"{id} is not an ID that starts with {prefix}.");
        }
        return localId;
    }

    private static StoreVariant ToStoreVariant(LocalVariant variant)
    {
        return new StoreVariant
        {
            Id = VariantId(variant.Id),
            ProductTitle = variant.ProductTitle,
            VariantTitle = variant.VariantTitle,
            Sku = variant.Sku,
            ImageUrl = variant.ImageUrl,
            TotalQuantity = variant.TotalQuantity,
            ShelfIds = variant.Shelves.OrderBy((LocalShelf shelf) => shelf.Id).Select((LocalShelf shelf) => ShelfIdPrefix + shelf.Id).ToList()
        };
    }
}
