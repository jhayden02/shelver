/***********************************************************************************************
*
*   VariantCatalogTests.cs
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

public class VariantCatalogTests
{
    [Fact]
    public async Task Search_BeforeFirstRead_WaitsForItAndMatchesTitlesAndSku()
    {
        FakeStore store = new FakeStore();
        store.AddVariant("Claw Hammer");
        store.AddVariant("Saw", "Large", "HAM-7");
        store.AddVariant("Wrench");
        VariantCatalog catalog = CreateCatalog(store);

        List<StoreVariant> found = await catalog.SearchAsync("ham");

        Assert.Equal(new List<string> { "Claw Hammer", "Saw" }, found.Select((StoreVariant variant) => variant.ProductTitle).Order());
    }

    [Fact]
    public async Task Search_AfterStoreChanges_UsesTheCopyUntilChecked()
    {
        FakeStore store = new FakeStore();
        string variantId = store.AddVariant("Hammer");
        VariantCatalog catalog = CreateCatalog(store);
        await catalog.LoadAsync();

        store.RenameProduct(variantId, "Mallet");

        Assert.Single(await catalog.SearchAsync("hammer"));
        await catalog.CheckForChangesAsync();
        Assert.Empty(await catalog.SearchAsync("hammer"));
        Assert.Single(await catalog.SearchAsync("mallet"));
    }

    [Fact]
    public async Task Check_NewVariant_AddsIt()
    {
        FakeStore store = new FakeStore();
        store.AddVariant("Hammer");
        VariantCatalog catalog = CreateCatalog(store);
        await catalog.LoadAsync();

        store.AddVariant("Hammock");
        await catalog.CheckForChangesAsync();

        Assert.Equal(2, (await catalog.SearchAsync("ham")).Count);
    }

    [Fact]
    public async Task Check_VariantDeleted_ReadsEverythingAgain()
    {
        FakeStore store = new FakeStore();
        string variantId = store.AddVariant("Hammer");
        store.AddVariant("Hammock");
        VariantCatalog catalog = CreateCatalog(store);
        await catalog.LoadAsync();

        store.DeleteVariant(variantId);
        await catalog.CheckForChangesAsync();

        Assert.Equal("Hammock", Assert.Single(await catalog.SearchAsync("ham")).ProductTitle);
    }

    private static VariantCatalog CreateCatalog(IStore store)
    {
        return new VariantCatalog(store, TimeProvider.System, NullLogger<VariantCatalog>.Instance);
    }
}
