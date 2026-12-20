using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shelver.Migrations
{
    /// <inheritdoc />
    public partial class RemoveBuildingState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "State",
                table: "Buildings");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "State",
                table: "Buildings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);
        }
    }
}
