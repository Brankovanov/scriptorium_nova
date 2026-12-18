using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scriptorium_Nova.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddPublicPublishing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AllowedOrigins",
                table: "Worlds",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShareToken",
                table: "Worlds",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Slug",
                table: "Worlds",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.Sql("UPDATE [Worlds] SET [Slug] = CONCAT('world-', [Id]);");

            migrationBuilder.AlterColumn<string>(
                name: "Slug",
                table: "Worlds",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Visibility",
                table: "Worlds",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsPublished",
                table: "Entries",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Worlds_Slug",
                table: "Worlds",
                column: "Slug",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Worlds_Slug",
                table: "Worlds");

            migrationBuilder.DropColumn(
                name: "AllowedOrigins",
                table: "Worlds");

            migrationBuilder.DropColumn(
                name: "ShareToken",
                table: "Worlds");

            migrationBuilder.DropColumn(
                name: "Slug",
                table: "Worlds");

            migrationBuilder.DropColumn(
                name: "Visibility",
                table: "Worlds");

            migrationBuilder.DropColumn(
                name: "IsPublished",
                table: "Entries");
        }
    }
}
