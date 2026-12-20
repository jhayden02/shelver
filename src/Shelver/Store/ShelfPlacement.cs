/***********************************************************************************************
*
*   ShelfPlacement.cs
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

// This is one shelf a variant is on, and its levels there, numbered from 1 at the bottom. In
// the store, the shelf is in the variant's location field and its levels in the levels field.
public class ShelfPlacement
{
    public string ShelfId { get; set; } = "";

    // An empty list means the variant is unplaced on this shelf.
    public List<int> Levels { get; set; } = new List<int>();

    // This combines placements on the same shelf into one, keeping the shelves' order and each
    // shelf's levels once, in order. Every write goes through this.
    public static List<ShelfPlacement> MergeByShelf(List<ShelfPlacement> placements)
    {
        return placements.GroupBy((ShelfPlacement placement) => placement.ShelfId).Select((IGrouping<string, ShelfPlacement> shelf) => new ShelfPlacement { ShelfId = shelf.Key, Levels = shelf.SelectMany((ShelfPlacement placement) => placement.Levels).Distinct().Order().ToList() }).ToList();
    }
}
