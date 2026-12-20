/***********************************************************************************************
*
*   ShelfFormViewModel.cs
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

// The add and edit shelf forms bind to this. Sizes are in decimal feet, and the numbers are
// nullable so a blank field reports "required" instead of silently becoming 0.
public class ShelfFormViewModel
{
    [Required]
    [StringLength(50)]
    public string Name { get; set; } = "";

    [Required]
    [Range(typeof(decimal), "0.5", "100")]
    [Display(Name = "Width (ft)")]
    public decimal? WidthFeet { get; set; }

    [Required]
    [Range(typeof(decimal), "0.5", "100")]
    [Display(Name = "Depth (ft)")]
    public decimal? DepthFeet { get; set; }

    [Required]
    [Range(1, 20)]
    [Display(Name = "Levels")]
    public int? LevelCount { get; set; }
}
