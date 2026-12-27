/***********************************************************************************************
*
*   VariantCatalog.cs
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

// This is a copy of every variant in the store, kept in memory so the Add search and the
// Products page answer as the user types. It is only read: every change reads the variant from
// the store first. It is read in full at startup, and each time Add or Products opens it is
// checked against the store.
public class VariantCatalog
{
    // The store's search can take a moment to see a change, so each check looks back this far
    // before the last one began.
    private static readonly TimeSpan SearchDelay = TimeSpan.FromMinutes(2);

    private readonly IStore _store;
    private readonly TimeProvider _clock;
    private readonly ILogger<VariantCatalog> _logger;
    private readonly object _lock = new object();
    private Dictionary<string, StoreVariant> _variantsById = new Dictionary<string, StoreVariant>();
    private bool _hasRead;
    private Task? _reading;
    private Task _checking = Task.CompletedTask;
    private DateTimeOffset _checkedFrom;

    public VariantCatalog(IStore store, TimeProvider clock, ILogger<VariantCatalog> logger)
    {
        _store = store;
        _clock = clock;
        _logger = logger;
    }

    // This starts the first full read, or retries it if it failed, and returns it.
    public Task LoadAsync()
    {
        lock (_lock)
        {
            if (_reading == null || _reading.IsFaulted)
            {
                _reading = ReadAllAsync();
            }
            return _reading;
        }
    }

    // This reads every variant again, unless a full read is already running.
    public Task ReloadAsync()
    {
        lock (_lock)
        {
            if (_reading == null || _reading.IsCompleted)
            {
                _reading = ReadAllAsync();
            }
            return _reading;
        }
    }

    // A search before the first full read waits for it. Later searches use the copy as it is,
    // even while it is being read again.
    public async Task<List<StoreVariant>> SearchAsync(string text)
    {
        await WaitForFirstReadAsync();
        lock (_lock)
        {
            return _variantsById.Values.Where((StoreVariant variant) => variant.ProductTitle.Contains(text, StringComparison.OrdinalIgnoreCase) || variant.VariantTitle.Contains(text, StringComparison.OrdinalIgnoreCase) || variant.Sku.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();
        }
    }

    // This returns the variant with the ID, or null when the copy has none, waiting for the
    // first full read as a search does.
    public async Task<StoreVariant?> FindAsync(string variantId)
    {
        await WaitForFirstReadAsync();
        lock (_lock)
        {
            return _variantsById.GetValueOrDefault(variantId);
        }
    }

    // This starts a check and returns it, so the caller need not wait. A check or full read
    // already running is returned instead, and a failed first read is retried. The check reads
    // the variants changed since the last one and the number of variants, and reads every
    // variant again if the number differs, which catches deleted variants.
    public Task CheckForChangesAsync()
    {
        lock (_lock)
        {
            if (_reading == null || _reading.IsFaulted)
            {
                return LoadAsync();
            }
            if (!_reading.IsCompleted)
            {
                return _reading;
            }
            if (_checking.IsCompleted)
            {
                _checking = CheckAsync();
            }
            return _checking;
        }
    }

    // A write calls this with the variants it wrote, holding their new shelves.
    public void Update(List<StoreVariant> variants)
    {
        lock (_lock)
        {
            foreach (StoreVariant variant in variants)
            {
                _variantsById[variant.Id] = variant;
            }
        }
    }

    public void Remove(List<string> variantIds)
    {
        lock (_lock)
        {
            foreach (string variantId in variantIds)
            {
                _variantsById.Remove(variantId);
            }
        }
    }

    private async Task WaitForFirstReadAsync()
    {
        bool hasRead;
        lock (_lock)
        {
            hasRead = _hasRead;
        }
        if (!hasRead)
        {
            await LoadAsync();
        }
    }

    private async Task ReadAllAsync()
    {
        DateTimeOffset startedAt = _clock.GetUtcNow();
        try
        {
            List<StoreVariant> variants = await _store.GetAllVariantsAsync();
            lock (_lock)
            {
                _variantsById = variants.ToDictionary((StoreVariant variant) => variant.Id);
                _hasRead = true;
                _checkedFrom = startedAt;
            }
        }
        catch (Exception exception) when (StoreFailure.Is(exception))
        {
            _logger.LogWarning(exception, "The store's variants could not be read.");
            throw;
        }
    }

    // A failed check is only logged, and the next one looks back to the same time.
    private async Task CheckAsync()
    {
        DateTimeOffset startedAt = _clock.GetUtcNow();
        try
        {
            DateTimeOffset since;
            lock (_lock)
            {
                since = _checkedFrom - SearchDelay;
            }
            List<StoreVariant> changed = await _store.GetVariantsChangedSinceAsync(since);
            int count = await _store.CountVariantsAsync();
            bool countDiffers;
            lock (_lock)
            {
                Update(changed);
                countDiffers = count != _variantsById.Count;
                if (!countDiffers)
                {
                    _checkedFrom = startedAt;
                }
            }
            if (countDiffers)
            {
                await ReloadAsync();
            }
        }
        catch (Exception exception) when (StoreFailure.Is(exception))
        {
            _logger.LogWarning(exception, "The store could not be checked for changed variants.");
        }
    }
}
