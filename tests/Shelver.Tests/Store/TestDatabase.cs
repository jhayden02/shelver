/***********************************************************************************************
*
*   TestDatabase.cs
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


using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Shelver.Data;
using Shelver.Models;

namespace Shelver.Tests.Store;

// This is an in-memory database for tests that need shelver's database without the whole app.
// Each context gets its own connection to the same shared database, so contexts can be used at
// the same time. The database lasts until this is disposed.
public class TestDatabase : IDisposable
{
    private readonly string _connectionString = $"Data Source=test-{Guid.NewGuid()};Mode=Memory;Cache=Shared";
    private readonly SqliteConnection _keepAliveConnection;

    public TestDatabase()
    {
        _keepAliveConnection = new SqliteConnection(_connectionString);
        _keepAliveConnection.Open();
        using ShelverDbContext database = CreateContext();
        database.Database.EnsureCreated();
    }

    public ShelverDbContext CreateContext()
    {
        return new ShelverDbContext(new DbContextOptionsBuilder<ShelverDbContext>().UseSqlite(_connectionString).Options);
    }

    // This adds shelves with the given names and store entry IDs to one floor of one building.
    public void AddShelves(Dictionary<string, string> namesByStoreEntryId)
    {
        using ShelverDbContext database = CreateContext();
        List<Shelf> shelves = namesByStoreEntryId.Select((KeyValuePair<string, string> shelf) => new Shelf { Name = shelf.Value, StoreEntryId = shelf.Key, WidthMm = 100, DepthMm = 100, LevelCount = 1 }).ToList();
        database.Buildings.Add(new Building { Name = $"Building {Guid.NewGuid()}", Floors = new List<Floor> { new Floor { WidthMm = 10000, HeightMm = 10000, Shelves = shelves } } });
        database.SaveChanges();
    }

    public void Dispose()
    {
        _keepAliveConnection.Dispose();
    }
}
