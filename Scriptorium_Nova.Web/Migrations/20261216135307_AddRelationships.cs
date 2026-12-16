using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scriptorium_Nova.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddRelationships : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "Entries",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "RelationshipTypes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    NameNormalized = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    InverseName = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    WorldId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RelationshipTypes", x => x.Id);
                    table.UniqueConstraint("AK_RelationshipTypes_Id_WorldId", x => new { x.Id, x.WorldId });
                    table.ForeignKey(
                        name: "FK_RelationshipTypes_Worlds_WorldId",
                        column: x => x.WorldId,
                        principalTable: "Worlds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Relationships",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SourceEntryId = table.Column<int>(type: "int", nullable: false),
                    TargetEntryId = table.Column<int>(type: "int", nullable: false),
                    RelationshipTypeId = table.Column<int>(type: "int", nullable: false),
                    WorldId = table.Column<int>(type: "int", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Relationships", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Relationships_Entries_SourceEntryId",
                        column: x => x.SourceEntryId,
                        principalTable: "Entries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Relationships_Entries_TargetEntryId",
                        column: x => x.TargetEntryId,
                        principalTable: "Entries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Relationships_RelationshipTypes_RelationshipTypeId_WorldId",
                        columns: x => new { x.RelationshipTypeId, x.WorldId },
                        principalTable: "RelationshipTypes",
                        principalColumns: new[] { "Id", "WorldId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RelationshipTypeSourceEntryTypes",
                columns: table => new
                {
                    RelationshipTypeId = table.Column<int>(type: "int", nullable: false),
                    EntryTypeId = table.Column<int>(type: "int", nullable: false),
                    WorldId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RelationshipTypeSourceEntryTypes", x => new { x.RelationshipTypeId, x.EntryTypeId });
                    table.ForeignKey(
                        name: "FK_RelationshipTypeSourceEntryTypes_EntryTypes_EntryTypeId_WorldId",
                        columns: x => new { x.EntryTypeId, x.WorldId },
                        principalTable: "EntryTypes",
                        principalColumns: new[] { "Id", "WorldId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RelationshipTypeSourceEntryTypes_RelationshipTypes_RelationshipTypeId_WorldId",
                        columns: x => new { x.RelationshipTypeId, x.WorldId },
                        principalTable: "RelationshipTypes",
                        principalColumns: new[] { "Id", "WorldId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RelationshipTypeTargetEntryTypes",
                columns: table => new
                {
                    RelationshipTypeId = table.Column<int>(type: "int", nullable: false),
                    EntryTypeId = table.Column<int>(type: "int", nullable: false),
                    WorldId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RelationshipTypeTargetEntryTypes", x => new { x.RelationshipTypeId, x.EntryTypeId });
                    table.ForeignKey(
                        name: "FK_RelationshipTypeTargetEntryTypes_EntryTypes_EntryTypeId_WorldId",
                        columns: x => new { x.EntryTypeId, x.WorldId },
                        principalTable: "EntryTypes",
                        principalColumns: new[] { "Id", "WorldId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_RelationshipTypeTargetEntryTypes_RelationshipTypes_RelationshipTypeId_WorldId",
                        columns: x => new { x.RelationshipTypeId, x.WorldId },
                        principalTable: "RelationshipTypes",
                        principalColumns: new[] { "Id", "WorldId" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Relationships_RelationshipTypeId_WorldId",
                table: "Relationships",
                columns: new[] { "RelationshipTypeId", "WorldId" });

            migrationBuilder.CreateIndex(
                name: "IX_Relationships_SourceEntryId_TargetEntryId_RelationshipTypeId",
                table: "Relationships",
                columns: new[] { "SourceEntryId", "TargetEntryId", "RelationshipTypeId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Relationships_TargetEntryId",
                table: "Relationships",
                column: "TargetEntryId");

            migrationBuilder.CreateIndex(
                name: "IX_RelationshipTypes_WorldId_NameNormalized",
                table: "RelationshipTypes",
                columns: new[] { "WorldId", "NameNormalized" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RelationshipTypeSourceEntryTypes_EntryTypeId_WorldId",
                table: "RelationshipTypeSourceEntryTypes",
                columns: new[] { "EntryTypeId", "WorldId" });

            migrationBuilder.CreateIndex(
                name: "IX_RelationshipTypeSourceEntryTypes_RelationshipTypeId_WorldId",
                table: "RelationshipTypeSourceEntryTypes",
                columns: new[] { "RelationshipTypeId", "WorldId" });

            migrationBuilder.CreateIndex(
                name: "IX_RelationshipTypeTargetEntryTypes_EntryTypeId_WorldId",
                table: "RelationshipTypeTargetEntryTypes",
                columns: new[] { "EntryTypeId", "WorldId" });

            migrationBuilder.CreateIndex(
                name: "IX_RelationshipTypeTargetEntryTypes_RelationshipTypeId_WorldId",
                table: "RelationshipTypeTargetEntryTypes",
                columns: new[] { "RelationshipTypeId", "WorldId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Relationships");

            migrationBuilder.DropTable(
                name: "RelationshipTypeSourceEntryTypes");

            migrationBuilder.DropTable(
                name: "RelationshipTypeTargetEntryTypes");

            migrationBuilder.DropTable(
                name: "RelationshipTypes");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Entries");
        }
    }
}
