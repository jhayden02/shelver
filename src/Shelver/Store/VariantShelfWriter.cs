/***********************************************************************************************
*
*   VariantShelfWriter.cs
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
using Shelver.Models;

namespace Shelver.Store;

// This is the only way shelver changes location, levels, and printable location fields. It
// reads each variant's current shelves, applies the change to them, and writes them all back.
// One lock covers every write, so two writes to the same variant can never overlap and lose
// one of the changes. Each write also updates the search's copy of the variants.
public class VariantShelfWriter
{
    private static readonly SemaphoreSlim WriteLock = new SemaphoreSlim(1, 1);

    private readonly IStore _store;
    private readonly ShelverDbContext _database;
    private readonly VariantCatalog _catalog;

    public VariantShelfWriter(IStore store, ShelverDbContext database, VariantCatalog catalog)
    {
        _store = store;
        _database = database;
        _catalog = catalog;
    }

    // The change receives a variant as read from the store and returns its new shelves. Variants are
    // read and written in groups of the most the store writes at once. Each group is written
    // completely or not at all, and the first group that fails stops the rest, so the result
    // says exactly which variants were written. A variant that no longer exists is not written,
    // and is reported and taken out of the copy.
    public async Task<ShelfChangeResult> ChangeShelvesAsync(List<string> variantIds, Func<StoreVariant, List<ShelfPlacement>> change)
    {
        ShelfChangeResult result = new ShelfChangeResult();
        await WriteLock.WaitAsync();
        try
        {
            foreach (string[] group in variantIds.Distinct().Chunk(IStore.MaxVariantsPerWrite))
            {
                List<StoreVariant> variants = await _store.GetVariantsAsync(group.ToList());
                List<string> missingIds = group.Except(variants.Select((StoreVariant variant) => variant.Id)).ToList();
                result.MissingVariantIds.AddRange(missingIds);
                _catalog.Remove(missingIds);
                List<VariantShelves> changes = variants.Select((StoreVariant variant) => new VariantShelves { VariantId = variant.Id, Shelves = change(variant) }).ToList();
                await AddLocationTextAsync(changes);
                await _store.SetVariantShelvesAsync(changes);
                result.WrittenVariantIds.AddRange(changes.Select((VariantShelves written) => written.VariantId));
                foreach ((StoreVariant variant, VariantShelves written) in variants.Zip(changes))
                {
                    variant.Shelves = ShelfPlacement.MergeByShelf(written.Shelves);
                    variant.LocationText = written.LocationText;
                }
                _catalog.Update(variants);
            }
        }
        catch (Exception exception) when (StoreFailure.Is(exception))
        {
            // The error is kept so the page can report it. The variants not yet written are
            // worked out from the result.
            result.Error = exception.Message;
        }
        finally
        {
            WriteLock.Release();
        }
        result.NotWrittenVariantIds.AddRange(variantIds.Distinct().Except(result.WrittenVariantIds));
        return result;
    }

    // The printable location lists the variant's shelves in name order, each with its levels
    // there, such as "B6-2, B6-3, C1". A shelf the variant is unplaced on shows its name alone.
    // Names come from shelver's database, so a renamed shelf must be saved before its variants
    // are rewritten. A shelf shelver does not have is left out.
    private async Task AddLocationTextAsync(List<VariantShelves> changes)
    {
        List<string> shelfIds = changes.SelectMany((VariantShelves change) => change.Shelves).Select((ShelfPlacement shelf) => shelf.ShelfId).Distinct().ToList();
        Dictionary<string, string> namesByShelfId = await _database.Shelves.Where((Shelf shelf) => shelfIds.Contains(shelf.StoreEntryId)).ToDictionaryAsync((Shelf shelf) => shelf.StoreEntryId, (Shelf shelf) => shelf.Name);
        foreach (VariantShelves change in changes)
        {
            List<ShelfPlacement> knownShelves = ShelfPlacement.MergeByShelf(change.Shelves).Where((ShelfPlacement shelf) => namesByShelfId.ContainsKey(shelf.ShelfId)).OrderBy((ShelfPlacement shelf) => namesByShelfId[shelf.ShelfId], StringComparer.OrdinalIgnoreCase).ToList();
            List<string> parts = knownShelves.SelectMany((ShelfPlacement shelf) => shelf.Levels.Count == 0 ? new List<string> { namesByShelfId[shelf.ShelfId] } : shelf.Levels.Select((int level) => $"{namesByShelfId[shelf.ShelfId]}-{level}").ToList()).ToList();
            change.LocationText = string.Join(", ", parts);
        }
    }
}

public class ShelfChangeResult
{
    public List<string> WrittenVariantIds { get; set; } = new List<string>();

    // These include variants that failed and variants that no longer exist.
    public List<string> NotWrittenVariantIds { get; set; } = new List<string>();

    public List<string> MissingVariantIds { get; set; } = new List<string>();

    public string? Error { get; set; }
}
