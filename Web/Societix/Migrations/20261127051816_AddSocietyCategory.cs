using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Societix.Migrations
{
    /// <inheritdoc />
    public partial class AddSocietyCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "Societies",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.UpdateData(
                table: "Societies",
                keyColumn: "Id",
                keyValue: 1,
                column: "Category",
                value: "General");

            migrationBuilder.UpdateData(
                table: "Societies",
                keyColumn: "Id",
                keyValue: 2,
                column: "Category",
                value: "General");

            migrationBuilder.UpdateData(
                table: "Societies",
                keyColumn: "Id",
                keyValue: 3,
                column: "Category",
                value: "General");

            migrationBuilder.UpdateData(
                table: "Societies",
                keyColumn: "Id",
                keyValue: 4,
                column: "Category",
                value: "General");

            migrationBuilder.UpdateData(
                table: "Societies",
                keyColumn: "Id",
                keyValue: 5,
                column: "Category",
                value: "General");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Category",
                table: "Societies");
        }
    }
}
