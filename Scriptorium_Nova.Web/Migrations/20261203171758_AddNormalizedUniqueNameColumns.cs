using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scriptorium_Nova.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddNormalizedUniqueNameColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EntryTypes_Name",
                table: "EntryTypes");

            migrationBuilder.DropIndex(
                name: "IX_Entries_WorldId_EntryTypeId_Name",
                table: "Entries");

            migrationBuilder.AddColumn<string>(
                name: "NameNormalized",
                table: "EntryTypes",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "NameNormalized",
                table: "Entries",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("UPDATE [EntryTypes] SET [NameNormalized] = UPPER(LTRIM(RTRIM([Name])))");
            migrationBuilder.Sql("UPDATE [Entries] SET [NameNormalized] = UPPER(LTRIM(RTRIM([Name])))");

            migrationBuilder.UpdateData(
                table: "EntryTypes",
                keyColumn: "Id",
                keyValue: 1,
                column: "NameNormalized",
                value: "FACTION");

            migrationBuilder.UpdateData(
                table: "EntryTypes",
                keyColumn: "Id",
                keyValue: 2,
                column: "NameNormalized",
                value: "LOCATION");

            migrationBuilder.UpdateData(
                table: "EntryTypes",
                keyColumn: "Id",
                keyValue: 3,
                column: "NameNormalized",
                value: "CHARACTER");

            migrationBuilder.UpdateData(
                table: "EntryTypes",
                keyColumn: "Id",
                keyValue: 4,
                column: "NameNormalized",
                value: "ARTIFACT");

            migrationBuilder.UpdateData(
                table: "EntryTypes",
                keyColumn: "Id",
                keyValue: 5,
                column: "NameNormalized",
                value: "EVENT");

            migrationBuilder.CreateIndex(
                name: "IX_EntryTypes_NameNormalized",
                table: "EntryTypes",
                column: "NameNormalized",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Entries_WorldId_EntryTypeId_NameNormalized",
                table: "Entries",
                columns: new[] { "WorldId", "EntryTypeId", "NameNormalized" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EntryTypes_NameNormalized",
                table: "EntryTypes");

            migrationBuilder.DropIndex(
                name: "IX_Entries_WorldId_EntryTypeId_NameNormalized",
                table: "Entries");

            migrationBuilder.DropColumn(
                name: "NameNormalized",
                table: "EntryTypes");

            migrationBuilder.DropColumn(
                name: "NameNormalized",
                table: "Entries");

            migrationBuilder.CreateIndex(
                name: "IX_EntryTypes_Name",
                table: "EntryTypes",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Entries_WorldId_EntryTypeId_Name",
                table: "Entries",
                columns: new[] { "WorldId", "EntryTypeId", "Name" },
                unique: true);
        }
    }
}
