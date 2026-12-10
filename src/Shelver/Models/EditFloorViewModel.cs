/***********************************************************************************************
*
*   EditFloorViewModel.cs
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

using System.ComponentModel.DataAnnotations;

namespace Shelver.Models;

// The size and offset form for one floor, in decimal feet. Like the create form, the numbers
// are nullable so a blank field reports "required" instead of silently becoming 0.
public class EditFloorViewModel
{
    [Required]
    [Range(typeof(decimal), "3", "3000")]
    [Display(Name = "Width (ft)")]
    public decimal? WidthFeet { get; set; }

    [Required]
    [Range(typeof(decimal), "3", "3000")]
    [Display(Name = "Height (ft)")]
    public decimal? HeightFeet { get; set; }

    [Required]
    [Range(typeof(decimal), "0", "3000")]
    [Display(Name = "Offset right (ft)")]
    public decimal? OffsetXFeet { get; set; }

    [Required]
    [Range(typeof(decimal), "0", "3000")]
    [Display(Name = "Offset down (ft)")]
    public decimal? OffsetYFeet { get; set; }

    // Feet are rounded to two decimals so the fields stay readable. A value typed with at most
    // two decimals is stored within half a millimeter, far less than 0.005 ft, so it rounds
    // back to exactly what was typed.
    public static EditFloorViewModel FromFloor(Floor floor)
    {
        return new EditFloorViewModel { WidthFeet = ToShownFeet(floor.WidthMm), HeightFeet = ToShownFeet(floor.HeightMm), OffsetXFeet = ToShownFeet(floor.OffsetXMm), OffsetYFeet = ToShownFeet(floor.OffsetYMm) };
    }

    private static decimal ToShownFeet(int millimeters)
    {
        return Math.Round(LengthUnits.MillimetersToFeet(millimeters), 2, MidpointRounding.AwayFromZero);
    }
}
