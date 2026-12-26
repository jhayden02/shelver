using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Shelver.Migrations
{
    /// <inheritdoc />
    public partial class AddShelfAudit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastAuditedAt",
                table: "Shelves",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastAuditedByUserId",
                table: "Shelves",
                type: "TEXT",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Shelves_LastAuditedByUserId",
                table: "Shelves",
                column: "LastAuditedByUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_Shelves_AspNetUsers_LastAuditedByUserId",
                table: "Shelves",
                column: "LastAuditedByUserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Shelves_AspNetUsers_LastAuditedByUserId",
                table: "Shelves");

            migrationBuilder.DropIndex(
                name: "IX_Shelves_LastAuditedByUserId",
                table: "Shelves");

            migrationBuilder.DropColumn(
                name: "LastAuditedAt",
                table: "Shelves");

            migrationBuilder.DropColumn(
                name: "LastAuditedByUserId",
                table: "Shelves");
        }
    }
}
