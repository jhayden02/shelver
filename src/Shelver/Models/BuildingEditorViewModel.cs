/***********************************************************************************************
*
*   BuildingEditorViewModel.cs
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

// The editor shows one building with one of its floors selected. The forms are kept separate
// from the building so a rejected post can show the values that were typed, not the saved ones.
public class BuildingEditorViewModel
{
    public Building Building { get; set; } = new Building();
    public Floor Floor { get; set; } = new Floor();
    public EditFloorViewModel FloorForm { get; set; } = new EditFloorViewModel();
    public RenameBuildingViewModel RenameForm { get; set; } = new RenameBuildingViewModel();
}
