using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shelver.Migrations
{
    /// <inheritdoc />
    public partial class AddFloors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Walls_Buildings_BuildingId",
                table: "Walls");

            migrationBuilder.DropColumn(
                name: "HeightMm",
                table: "Buildings");

            migrationBuilder.DropColumn(
                name: "WidthMm",
                table: "Buildings");

            migrationBuilder.RenameColumn(
                name: "BuildingId",
                table: "Walls",
                newName: "FloorId");

            migrationBuilder.RenameIndex(
                name: "IX_Walls_BuildingId",
                table: "Walls",
                newName: "IX_Walls_FloorId");

            migrationBuilder.CreateTable(
                name: "Floors",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    BuildingId = table.Column<int>(type: "INTEGER", nullable: false),
                    Number = table.Column<int>(type: "INTEGER", nullable: false),
                    WidthMm = table.Column<int>(type: "INTEGER", nullable: false),
                    HeightMm = table.Column<int>(type: "INTEGER", nullable: false),
                    OffsetXMm = table.Column<int>(type: "INTEGER", nullable: false),
                    OffsetYMm = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Floors", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Floors_Buildings_BuildingId",
                        column: x => x.BuildingId,
                        principalTable: "Buildings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Floors_BuildingId",
                table: "Floors",
                column: "BuildingId");

            migrationBuilder.AddForeignKey(
                name: "FK_Walls_Floors_FloorId",
                table: "Walls",
                column: "FloorId",
                principalTable: "Floors",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Walls_Floors_FloorId",
                table: "Walls");

            migrationBuilder.DropTable(
                name: "Floors");

            migrationBuilder.RenameColumn(
                name: "FloorId",
                table: "Walls",
                newName: "BuildingId");

            migrationBuilder.RenameIndex(
                name: "IX_Walls_FloorId",
                table: "Walls",
                newName: "IX_Walls_BuildingId");

            migrationBuilder.AddColumn<int>(
                name: "HeightMm",
                table: "Buildings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "WidthMm",
                table: "Buildings",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddForeignKey(
                name: "FK_Walls_Buildings_BuildingId",
                table: "Walls",
                column: "BuildingId",
                principalTable: "Buildings",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
