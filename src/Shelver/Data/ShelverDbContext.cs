/***********************************************************************************************
*
*   ShelverDbContext.cs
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

using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Shelver.Models;

namespace Shelver.Data;

// The Identity base class adds the tables for accounts, roles, and the links between them.
public class ShelverDbContext : IdentityDbContext<ShelverUser>
{
    public ShelverDbContext(DbContextOptions<ShelverDbContext> options) : base(options)
    {
    }

    public DbSet<Building> Buildings => Set<Building>();
    public DbSet<Floor> Floors => Set<Floor>();
    public DbSet<Wall> Walls => Set<Wall>();
    public DbSet<Door> Doors => Set<Door>();
    public DbSet<Shelf> Shelves => Set<Shelf>();

    // Shelf names are unique across every building, ignoring case, so B6 and b6 cannot both
    // exist. Accounts are only deleted along with everything else, and a shelf's last audit is
    // then cleared rather than blocking the deletion.
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.Entity<Shelf>().Property((Shelf shelf) => shelf.Name).UseCollation("NOCASE");
        builder.Entity<Shelf>().HasIndex((Shelf shelf) => shelf.Name).IsUnique();
        builder.Entity<Shelf>().HasOne((Shelf shelf) => shelf.LastAuditedBy).WithMany().HasForeignKey((Shelf shelf) => shelf.LastAuditedByUserId).OnDelete(DeleteBehavior.SetNull);
    }
}
