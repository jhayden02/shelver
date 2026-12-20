/***********************************************************************************************
*
*   Wall.cs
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

public class Wall
{
    public const int ThicknessMm = 150;

    public int Id { get; set; }
    public int FloorId { get; set; }
    public int StartX { get; set; }
    public int StartY { get; set; }
    public int EndX { get; set; }
    public int EndY { get; set; }
    public List<Door> Doors { get; set; } = new List<Door>();

    // This is the direction from the start point to the end point, measured clockwise from
    // the positive x axis because y increases downward.
    public double AngleDegrees => Math.Atan2(EndY - StartY, EndX - StartX) * 180.0 / Math.PI;

    // Walls are only ever horizontal or vertical, so the length is the one coordinate that
    // differs between the ends.
    public int LengthMm => Math.Abs(EndX - StartX) + Math.Abs(EndY - StartY);

    // This returns why the wall breaks a rule on the floor, or null when it breaks none.
    public string? FindProblem(Floor floor)
    {
        if (StartX != EndX && StartY != EndY)
        {
            return "A wall must be horizontal or vertical.";
        }
        if (LengthMm == 0)
        {
            return "A wall must have a length.";
        }
        if (!floor.Contains(StartX, StartY) || !floor.Contains(EndX, EndY))
        {
            return $"A wall must lie within floor {floor.Number}.";
        }
        if (Doors.Any((Door door) => door.OffsetMm - Door.WidthMm / 2 < 0 || door.OffsetMm + Door.WidthMm / 2 > LengthMm))
        {
            return "Every door must still fit on its wall.";
        }
        return null;
    }
}
