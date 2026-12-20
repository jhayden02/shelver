/***********************************************************************************************
*
*   VariantShelves.cs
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

// This is the whole list of shelves, with levels, one variant should be on after a write.
public class VariantShelves
{
    public string VariantId { get; set; } = "";
    public List<ShelfPlacement> Shelves { get; set; } = new List<ShelfPlacement>();

    // This is written to the printable location field. When it is empty, the field is removed.
    public string LocationText { get; set; } = "";
}
