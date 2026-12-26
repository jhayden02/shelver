/***********************************************************************************************
*
*   Shelf.cs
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

// A shelf is a rectangle on a floor, turned in 90-degree steps. Unturned, its width runs along
// x, its depth along y, and its front is its bottom edge; turning is clockwise. Its position is
// the top-left corner of its footprint, the rectangle it covers as turned.
public class Shelf
{
    public int Id { get; set; }
    public int FloorId { get; set; }

    // This is unique across all buildings, ignoring case.
    public string Name { get; set; } = "";

    public int LeftMm { get; set; }
    public int TopMm { get; set; }
    public int WidthMm { get; set; }
    public int DepthMm { get; set; }

    // This is 0, 90, 180, or 270.
    public int RotationDegrees { get; set; }

    public int LevelCount { get; set; }

    // This is the ID of the shelf's Shelf entry in the store.
    public string StoreEntryId { get; set; } = "";

    // These are the shelf's last audit: when a user confirmed it matches shelver exactly, and
    // who. Each audit replaces the last. They are null until the shelf is first audited.
    public DateTimeOffset? LastAuditedAt { get; set; }
    public string? LastAuditedByUserId { get; set; }
    public ShelverUser? LastAuditedBy { get; set; }

    private bool IsTurnedSideways => RotationDegrees == 90 || RotationDegrees == 270;
    public int FootprintWidthMm => IsTurnedSideways ? DepthMm : WidthMm;
    public int FootprintHeightMm => IsTurnedSideways ? WidthMm : DepthMm;
    public int RightMm => LeftMm + FootprintWidthMm;
    public int BottomMm => TopMm + FootprintHeightMm;

    // This turns the shelf a quarter turn clockwise about its center, rounded to whole
    // millimeters.
    public void Rotate()
    {
        double centerX = LeftMm + FootprintWidthMm / 2.0;
        double centerY = TopMm + FootprintHeightMm / 2.0;
        RotationDegrees = (RotationDegrees + 90) % 360;
        LeftMm = (int)Math.Round(centerX - FootprintWidthMm / 2.0, MidpointRounding.AwayFromZero);
        TopMm = (int)Math.Round(centerY - FootprintHeightMm / 2.0, MidpointRounding.AwayFromZero);
    }

    // This returns why the shelf breaks a rule on the floor, or null when it breaks none. Shelves
    // may touch walls and each other but not overlap them. A wall covers its thickness on both
    // sides of its line and past each end, as it is drawn.
    public string? FindProblem(Floor floor)
    {
        if (LeftMm < 0 || TopMm < 0 || RightMm > floor.WidthMm || BottomMm > floor.HeightMm)
        {
            return $"Shelf {Name} must lie within floor {floor.Number}.";
        }
        int halfThickness = Wall.ThicknessMm / 2;
        if (floor.Walls.Any((Wall wall) => Overlaps(Math.Min(wall.StartX, wall.EndX) - halfThickness, Math.Min(wall.StartY, wall.EndY) - halfThickness, Math.Max(wall.StartX, wall.EndX) + halfThickness, Math.Max(wall.StartY, wall.EndY) + halfThickness)))
        {
            return $"Shelf {Name} cannot overlap a wall.";
        }
        Shelf? overlapped = floor.Shelves.FirstOrDefault((Shelf other) => other != this && Overlaps(other.LeftMm, other.TopMm, other.RightMm, other.BottomMm));
        if (overlapped != null)
        {
            return $"Shelves {Name} and {overlapped.Name} cannot overlap.";
        }
        return null;
    }

    // Rectangles that only share an edge do not overlap.
    private bool Overlaps(int left, int top, int right, int bottom)
    {
        return LeftMm < right && left < RightMm && TopMm < bottom && top < BottomMm;
    }
}
