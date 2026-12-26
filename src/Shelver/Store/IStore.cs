/***********************************************************************************************
*
*   IStore.cs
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

namespace Shelver.Store;

// This is every way shelver reads from or writes to the store. IDs are Shopify's global IDs,
// such as gid://shopify/Metaobject/123. Methods that take a list accept any number of items,
// except SetVariantShelvesAsync.
public interface IStore
{
    // Each variant is written as three metafields, its location, levels, and printable location
    // fields, and Shopify writes at most 25 metafields in one call.
    public const int MaxVariantsPerWrite = 8;

    // This creates the Shelf metaobject definition and the variant location, levels, and
    // printable location field definitions if they do not exist yet.
    Task CreateDefinitionsAsync();

    Task<List<StoreVariant>> GetAllVariantsAsync();

    // This returns the variants changed after the given time, and every variant of the products
    // changed after it, since a change to a product may not count as a change to its variants.
    Task<List<StoreVariant>> GetVariantsChangedSinceAsync(DateTimeOffset since);

    Task<int> CountVariantsAsync();
    Task<List<StoreVariant>> GetVariantsAsync(List<string> variantIds);
    Task<List<StoreVariant>> GetVariantsOnShelfAsync(string shelfId);
    Task<List<StoreVariant>> GetVariantsWithNoShelfAsync();

    // This replaces each variant's whole location, levels, and printable location fields, for
    // at most MaxVariantsPerWrite variants in one call. Use VariantShelfWriter instead of
    // calling this directly, so the current shelves are read first and writes do not overlap.
    Task SetVariantShelvesAsync(List<VariantShelves> changes);

    // This returns the new entry's ID. The entry's own ID is ignored.
    Task<string> CreateShelfAsync(ShelfEntry entry);

    Task UpdateShelvesAsync(List<ShelfEntry> entries);
    Task DeleteShelfAsync(string shelfId);
}
