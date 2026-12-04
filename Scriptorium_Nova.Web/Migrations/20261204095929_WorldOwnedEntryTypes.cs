using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scriptorium_Nova.Web.Migrations
{
    /// <inheritdoc />
    public partial class WorldOwnedEntryTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Entries_EntryTypes_EntryTypeId",
                table: "Entries");

            migrationBuilder.DropIndex(
                name: "IX_EntryTypes_NameNormalized",
                table: "EntryTypes");

            migrationBuilder.DropIndex(
                name: "IX_Entries_EntryTypeId",
                table: "Entries");

            migrationBuilder.AddColumn<int>(
                name: "WorldId",
                table: "EntryTypes",
                type: "int",
                nullable: true);

            migrationBuilder.Sql("""
                SELECT [Id], [Name], [NameNormalized], [Description]
                INTO #LegacyEntryTypes FROM [EntryTypes];

                INSERT INTO [EntryTypes] ([Name], [NameNormalized], [Description], [WorldId])
                SELECT t.[Name], t.[NameNormalized], t.[Description], w.[Id]
                FROM #LegacyEntryTypes t CROSS JOIN [Worlds] w;

                UPDATE e SET [EntryTypeId] = scoped.[Id]
                FROM [Entries] e
                JOIN #LegacyEntryTypes legacy ON legacy.[Id] = e.[EntryTypeId]
                JOIN [EntryTypes] scoped ON scoped.[WorldId] = e.[WorldId]
                    AND scoped.[NameNormalized] = legacy.[NameNormalized];

                DELETE FROM [EntryTypes] WHERE [WorldId] IS NULL;
                DROP TABLE #LegacyEntryTypes;
                """);

            migrationBuilder.AlterColumn<int>(
                name: "WorldId",
                table: "EntryTypes",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddUniqueConstraint(
                name: "AK_EntryTypes_Id_WorldId",
                table: "EntryTypes",
                columns: new[] { "Id", "WorldId" });

            migrationBuilder.CreateIndex(
                name: "IX_EntryTypes_WorldId_NameNormalized",
                table: "EntryTypes",
                columns: new[] { "WorldId", "NameNormalized" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Entries_EntryTypeId_WorldId",
                table: "Entries",
                columns: new[] { "EntryTypeId", "WorldId" });

            migrationBuilder.AddForeignKey(
                name: "FK_Entries_EntryTypes_EntryTypeId_WorldId",
                table: "Entries",
                columns: new[] { "EntryTypeId", "WorldId" },
                principalTable: "EntryTypes",
                principalColumns: new[] { "Id", "WorldId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_EntryTypes_Worlds_WorldId",
                table: "EntryTypes",
                column: "WorldId",
                principalTable: "Worlds",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException(
                "World-specific entry types cannot be merged safely. Restore a pre-migration database backup to downgrade.");
        }
    }
}
