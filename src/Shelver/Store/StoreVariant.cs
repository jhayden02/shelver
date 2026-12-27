/***********************************************************************************************
*
*   StoreVariant.cs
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

public class StoreVariant
{
    public string Id { get; set; } = "";
    public string ProductTitle { get; set; } = "";

    // This opens the variant in the store's admin.
    public string VariantAdminUrl { get; set; } = "";
    public string VariantTitle { get; set; } = "";
    public string Sku { get; set; } = "";
    public string? ImageUrl { get; set; }

    // The store tracks quantity per site, not per shelf, so this is the total across sites.
    public int TotalQuantity { get; set; }

    // These are the shelves the variant's location field references, in its order, each with
    // the variant's levels from the levels field.
    public List<ShelfPlacement> Shelves { get; set; } = new List<ShelfPlacement>();

    // This is the variant's printable location field, the names of its shelves for other apps
    // to show, such as "B6, C1". It is empty when the variant has no such field.
    public string LocationText { get; set; } = "";
}
