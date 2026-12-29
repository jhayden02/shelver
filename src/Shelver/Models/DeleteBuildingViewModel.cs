/***********************************************************************************************
*
*   DeleteBuildingViewModel.cs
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

// The confirmation page for deleting a building. The building is deleted only when the name
// typed matches its name.
public class DeleteBuildingViewModel
{
    public int BuildingId { get; set; }
    public string BuildingName { get; set; } = "";
    public int ShelfCount { get; set; }

    // This is null when the store's variants could not be read.
    public int? VariantCount { get; set; }

    public string TypedName { get; set; } = "";

    // This says why the last attempt did not delete the building, or is null.
    public string? Problem { get; set; }
}
