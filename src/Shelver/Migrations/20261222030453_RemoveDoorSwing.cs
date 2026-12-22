using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shelver.Migrations
{
    /// <inheritdoc />
    public partial class RemoveDoorSwing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "HingeEnd",
                table: "Doors");

            migrationBuilder.DropColumn(
                name: "SwingSide",
                table: "Doors");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "HingeEnd",
                table: "Doors",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SwingSide",
                table: "Doors",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }
    }
}
