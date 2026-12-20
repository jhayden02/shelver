using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shelver.Migrations
{
    /// <inheritdoc />
    public partial class RemoveFloorOffsets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Walls were stored in the building's shared coordinates. Each floor now starts at
            // its own top-left corner, so its walls move by its offset to stay where they were.
            migrationBuilder.Sql("""
                UPDATE Walls SET
                    StartX = StartX - (SELECT OffsetXMm FROM Floors WHERE Floors.Id = Walls.FloorId),
                    EndX = EndX - (SELECT OffsetXMm FROM Floors WHERE Floors.Id = Walls.FloorId),
                    StartY = StartY - (SELECT OffsetYMm FROM Floors WHERE Floors.Id = Walls.FloorId),
                    EndY = EndY - (SELECT OffsetYMm FROM Floors WHERE Floors.Id = Walls.FloorId);
                """);

            migrationBuilder.DropColumn(
                name: "OffsetXMm",
                table: "Floors");

            migrationBuilder.DropColumn(
                name: "OffsetYMm",
                table: "Floors");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "OffsetXMm",
                table: "Floors",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "OffsetYMm",
                table: "Floors",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }
    }
}
