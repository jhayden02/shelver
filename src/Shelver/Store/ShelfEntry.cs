/***********************************************************************************************
*
*   ShelfEntry.cs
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

namespace Shelver.Store;

// This is one Shelf metaobject entry. Its fields are still being decided.
public class ShelfEntry
{
    public string Id { get; set; } = "";
    public string Room { get; set; } = "";
    public int Position { get; set; }

    // This is Room followed by Position, such as A5.
    public string Name => $"{Room}{Position}";
}
