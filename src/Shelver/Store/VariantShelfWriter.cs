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

namespace Shelver.Store;

// This is the only way shelver changes location and levels fields. It reads each variant's
// current shelves, applies the change to them, and writes them all back. One lock covers every
// write, so two writes to the same variant can never overlap and lose one of the changes.
public class VariantShelfWriter
{
    private static readonly SemaphoreSlim WriteLock = new SemaphoreSlim(1, 1);

    private readonly IStore _store;

    public VariantShelfWriter(IStore store)
    {
        _store = store;
    }

    // The change receives a variant's current shelves and returns its new ones. Variants are
    // read and written in groups of the most the store writes at once. Each group is written
    // completely or not at all, and the first group that fails stops the rest, so the result
    // says exactly which variants were written. A variant that no longer exists is not written.
    public async Task<ShelfChangeResult> ChangeShelvesAsync(List<string> variantIds, Func<List<ShelfPlacement>, List<ShelfPlacement>> change)
    {
        ShelfChangeResult result = new ShelfChangeResult();
        await WriteLock.WaitAsync();
        try
        {
            foreach (string[] group in variantIds.Distinct().Chunk(IStore.MaxVariantsPerWrite))
            {
                List<StoreVariant> variants = await _store.GetVariantsAsync(group.ToList());
                List<VariantShelves> changes = variants.Select((StoreVariant variant) => new VariantShelves { VariantId = variant.Id, Shelves = change(variant.Shelves) }).ToList();
                await _store.SetVariantShelvesAsync(changes);
                result.WrittenVariantIds.AddRange(changes.Select((VariantShelves written) => written.VariantId));
            }
        }
        catch (Exception exception) when (exception is HttpRequestException || exception is TaskCanceledException || exception is InvalidOperationException)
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
}

public class ShelfChangeResult
{
    public List<string> WrittenVariantIds { get; set; } = new List<string>();

    // These include variants that failed and variants that no longer exist.
    public List<string> NotWrittenVariantIds { get; set; } = new List<string>();

    public string? Error { get; set; }
}
