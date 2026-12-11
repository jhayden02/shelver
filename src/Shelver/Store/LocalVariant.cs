/***********************************************************************************************
*
*   LocalVariant.cs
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

// This is a variant kept in shelver's own database by LocalStore, standing in for a Shopify
// variant and its location field.
public class LocalVariant
{
    public int Id { get; set; }
    public string ProductTitle { get; set; } = "";
    public string VariantTitle { get; set; } = "";
    public string Sku { get; set; } = "";
    public string? ImageUrl { get; set; }
    public int TotalQuantity { get; set; }
    public List<LocalShelf> Shelves { get; set; } = new List<LocalShelf>();
}
