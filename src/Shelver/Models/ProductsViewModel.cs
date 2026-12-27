/***********************************************************************************************
*
*   ProductsViewModel.cs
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

namespace Shelver.Models;

// Products lists every variant matching the search, or with a variant chosen, shows that
// variant over the shelves it is on.
public class ProductsViewModel
{
    public string? Search { get; set; }

    // This is "status" when sorted by shelf status, and "name" otherwise.
    public string Sort { get; set; } = "name";

    public List<StoreVariant> Results { get; set; } = new List<StoreVariant>();

    // This is the chosen variant's ID, or null while the results are shown.
    public string? VariantId { get; set; }

    // This is the chosen variant, or null when the store no longer has it.
    public StoreVariant? Variant { get; set; }

    public List<ProductShelf> Shelves { get; set; } = new List<ProductShelf>();

    // This is why the variants could not be read, or the chosen one shown, if so.
    public string? Problem { get; set; }
}

// This is one shelf the chosen variant is on.
public class ProductShelf
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string BuildingName { get; set; } = "";
    public int FloorNumber { get; set; }

    // This is the variant's levels on the shelf, such as "Levels 2, 4", or "Unplaced".
    public string Levels { get; set; } = "";
}
