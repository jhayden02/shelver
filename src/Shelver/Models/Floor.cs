/***********************************************************************************************
*
*   Floor.cs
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

namespace Shelver.Models;

// A floor is a rectangle placed in its building's shared coordinates by its offset, so a point
// on one floor is directly above the same point on the floor below. Everything drawn on a
// floor uses the same shared coordinates, so changing the offset moves nothing on the floor.
public class Floor
{
    public int Id { get; set; }
    public int BuildingId { get; set; }

    // Floors are numbered 1, 2, 3 upward within their building.
    public int Number { get; set; }

    public int WidthMm { get; set; }
    public int HeightMm { get; set; }
    public int OffsetXMm { get; set; }
    public int OffsetYMm { get; set; }
    public List<Wall> Walls { get; set; } = new List<Wall>();

    // Points on the floor's edge count as inside, so a wall can run along it.
    public bool Contains(int x, int y)
    {
        return x >= OffsetXMm && x <= OffsetXMm + WidthMm && y >= OffsetYMm && y <= OffsetYMm + HeightMm;
    }
}
