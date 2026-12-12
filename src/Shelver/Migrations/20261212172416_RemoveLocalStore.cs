using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shelver.Migrations
{
    /// <inheritdoc />
    public partial class RemoveLocalStore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LocalShelfLocalVariant");

            migrationBuilder.DropTable(
                name: "LocalShelves");

            migrationBuilder.DropTable(
                name: "LocalVariants");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LocalShelves",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Position = table.Column<int>(type: "INTEGER", nullable: false),
                    Room = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LocalShelves", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LocalVariants",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ImageUrl = table.Column<string>(type: "TEXT", nullable: true),
                    ProductTitle = table.Column<string>(type: "TEXT", nullable: false),
                    Sku = table.Column<string>(type: "TEXT", nullable: false),
                    TotalQuantity = table.Column<int>(type: "INTEGER", nullable: false),
                    VariantTitle = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LocalVariants", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "LocalShelfLocalVariant",
                columns: table => new
                {
                    ShelvesId = table.Column<int>(type: "INTEGER", nullable: false),
                    VariantsId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LocalShelfLocalVariant", x => new { x.ShelvesId, x.VariantsId });
                    table.ForeignKey(
                        name: "FK_LocalShelfLocalVariant_LocalShelves_ShelvesId",
                        column: x => x.ShelvesId,
                        principalTable: "LocalShelves",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LocalShelfLocalVariant_LocalVariants_VariantsId",
                        column: x => x.VariantsId,
                        principalTable: "LocalVariants",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LocalShelfLocalVariant_VariantsId",
                table: "LocalShelfLocalVariant",
                column: "VariantsId");
        }
    }
}
