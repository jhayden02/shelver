/***********************************************************************************************
*
*   ShelfListViewModel.cs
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

// The Shelves page lists every shelf, sorted by its last audit or by its name.
public class ShelfListViewModel
{
    // This is "name" when sorted by name, and "audit" otherwise.
    public string Sort { get; set; } = "audit";

    public List<ShelfListItem> Shelves { get; set; } = new List<ShelfListItem>();
}

public class ShelfListItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string BuildingName { get; set; } = "";
    public int FloorNumber { get; set; }

    // This is the shelf's last audit as text, as the shelf view shows it.
    public string LastAudit { get; set; } = "";
}
