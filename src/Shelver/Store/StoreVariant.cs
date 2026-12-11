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
    public string VariantTitle { get; set; } = "";
    public string Sku { get; set; } = "";
    public string? ImageUrl { get; set; }

    // The store tracks quantity per site, not per shelf, so this is the total across sites.
    public int TotalQuantity { get; set; }

    // These are the IDs of the Shelf entries the variant's location field references.
    public List<string> ShelfIds { get; set; } = new List<string>();
}
