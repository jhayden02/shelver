/***********************************************************************************************
*
*   Door.cs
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

public class Door
{
    // This is the width of one leaf. A single door is one leaf wide and a double door two.
    public const int LeafWidthMm = 900;

    public int Id { get; set; }
    public int WallId { get; set; }

    // This is the distance along the wall from its start point to the door's center.
    public int OffsetMm { get; set; }

    public DoorSwingSide SwingSide { get; set; }

    // A double door is hinged at both ends, so this applies only to a single door.
    public DoorHingeEnd HingeEnd { get; set; }

    public DoorKind Kind { get; set; }

    public int WidthMm => Kind == DoorKind.Double ? 2 * LeafWidthMm : LeafWidthMm;

    // These are the distances along the wall from its start point to the opening's two edges.
    public int StartMm => OffsetMm - WidthMm / 2;
    public int EndMm => OffsetMm + WidthMm / 2;
}
