using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Slambook.Api.Migrations
{
    /// <inheritdoc />
    public partial class BookThemes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Theme",
                table: "Books",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "pink");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Books_Theme",
                table: "Books",
                sql: "\"Theme\" IN ('pink', 'lavender', 'lime')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Books_Theme",
                table: "Books");

            migrationBuilder.DropColumn(
                name: "Theme",
                table: "Books");
        }
    }
}
