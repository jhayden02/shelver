/***********************************************************************************************
*
*   Building.cs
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

// All measurements are whole millimeters from the building's top-left corner, with y
// increasing downward to match SVG.
public class Building
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int WidthMm { get; set; }
    public int HeightMm { get; set; }
    public BuildingState State { get; set; } = BuildingState.Setup;
    public List<Wall> Walls { get; set; } = new List<Wall>();
}
