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

// This is the only way shelver changes location fields. It reads each variant's current list,
// applies the change to it, and writes the whole list back. One lock covers every write, so
// two writes to the same variant can never overlap and lose one of the changes.
public class VariantShelfWriter
{
    private static readonly SemaphoreSlim WriteLock = new SemaphoreSlim(1, 1);

    private readonly IStore _store;

    public VariantShelfWriter(IStore store)
    {
        _store = store;
    }

    // The change receives a variant's current shelf IDs and returns its new ones.
    public async Task ChangeShelvesAsync(List<string> variantIds, Func<List<string>, List<string>> change)
    {
        await WriteLock.WaitAsync();
        try
        {
            List<StoreVariant> variants = await _store.GetVariantsAsync(variantIds);
            List<VariantShelves> changes = variants.Select((StoreVariant variant) => new VariantShelves { VariantId = variant.Id, ShelfIds = change(variant.ShelfIds) }).ToList();
            await _store.SetVariantShelvesAsync(changes);
        }
        finally
        {
            WriteLock.Release();
        }
    }
}
