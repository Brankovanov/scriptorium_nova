using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scriptorium_Nova.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddWorldOwnership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Entries_EntryTypeId_Name",
                table: "Entries");

            migrationBuilder.AddColumn<string>(
                name: "AuthorId",
                table: "Notes",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CreatedById",
                table: "Entries",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WorldId",
                table: "Entries",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Worlds",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    OwnerId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    CreatedOn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ModifiedOn = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Worlds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Worlds_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WorldMembers",
                columns: table => new
                {
                    WorldId = table.Column<int>(type: "int", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    Role = table.Column<int>(type: "int", nullable: false),
                    AddedOn = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorldMembers", x => new { x.WorldId, x.UserId });
                    table.ForeignKey(
                        name: "FK_WorldMembers_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WorldMembers_Worlds_WorldId",
                        column: x => x.WorldId,
                        principalTable: "Worlds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.Sql(@"
                IF EXISTS (SELECT 1 FROM [Entries])
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM [AspNetUsers] WHERE [Id] = N'legacy-import')
                    BEGIN
                        INSERT INTO [AspNetUsers]
                            ([Id], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed],
                             [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed],
                             [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount], [DisplayName])
                        VALUES
                            (N'legacy-import', N'legacy-import@scriptorium.invalid', N'LEGACY-IMPORT@SCRIPTORIUM.INVALID',
                             N'legacy-import@scriptorium.invalid', N'LEGACY-IMPORT@SCRIPTORIUM.INVALID', 1,
                             NULL, CONVERT(nvarchar(36), NEWID()), CONVERT(nvarchar(36), NEWID()), NULL, 0, 0, NULL, 1, 0,
                             N'Legacy import');
                    END;

                    DECLARE @OwnerId nvarchar(450) = N'legacy-import';
                    DECLARE @WorldId int;

                    INSERT INTO [Worlds] ([Name], [OwnerId], [CreatedOn])
                    VALUES (N'Imported World', @OwnerId, SYSUTCDATETIME());
                    SET @WorldId = CONVERT(int, SCOPE_IDENTITY());

                    INSERT INTO [WorldMembers] ([WorldId], [UserId], [Role], [AddedOn])
                    SELECT @WorldId, [Id], CASE WHEN [Id] = @OwnerId THEN 3 ELSE 2 END, SYSUTCDATETIME()
                    FROM [AspNetUsers];

                    UPDATE [Entries]
                    SET [WorldId] = @WorldId, [CreatedById] = @OwnerId;

                    UPDATE [Notes]
                    SET [AuthorId] = @OwnerId;
                END;");

            migrationBuilder.AlterColumn<string>(
                name: "AuthorId",
                table: "Notes",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "CreatedById",
                table: "Entries",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)",
                oldNullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "WorldId",
                table: "Entries",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notes_AuthorId",
                table: "Notes",
                column: "AuthorId");

            migrationBuilder.CreateIndex(
                name: "IX_Entries_CreatedById",
                table: "Entries",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_Entries_EntryTypeId",
                table: "Entries",
                column: "EntryTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_Entries_WorldId_EntryTypeId_Name",
                table: "Entries",
                columns: new[] { "WorldId", "EntryTypeId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WorldMembers_UserId",
                table: "WorldMembers",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Worlds_OwnerId",
                table: "Worlds",
                column: "OwnerId");

            migrationBuilder.AddForeignKey(
                name: "FK_Entries_AspNetUsers_CreatedById",
                table: "Entries",
                column: "CreatedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Entries_Worlds_WorldId",
                table: "Entries",
                column: "WorldId",
                principalTable: "Worlds",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Notes_AspNetUsers_AuthorId",
                table: "Notes",
                column: "AuthorId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Entries_AspNetUsers_CreatedById",
                table: "Entries");

            migrationBuilder.DropForeignKey(
                name: "FK_Entries_Worlds_WorldId",
                table: "Entries");

            migrationBuilder.DropForeignKey(
                name: "FK_Notes_AspNetUsers_AuthorId",
                table: "Notes");

            migrationBuilder.DropTable(
                name: "WorldMembers");

            migrationBuilder.DropTable(
                name: "Worlds");

            migrationBuilder.Sql(@"
                DELETE FROM [AspNetUsers]
                WHERE [Id] = N'legacy-import'
                  AND [Email] = N'legacy-import@scriptorium.invalid'
                  AND [DisplayName] = N'Legacy import'
                  AND [PasswordHash] IS NULL;");

            migrationBuilder.DropIndex(
                name: "IX_Notes_AuthorId",
                table: "Notes");

            migrationBuilder.DropIndex(
                name: "IX_Entries_CreatedById",
                table: "Entries");

            migrationBuilder.DropIndex(
                name: "IX_Entries_EntryTypeId",
                table: "Entries");

            migrationBuilder.DropIndex(
                name: "IX_Entries_WorldId_EntryTypeId_Name",
                table: "Entries");

            migrationBuilder.DropColumn(
                name: "AuthorId",
                table: "Notes");

            migrationBuilder.DropColumn(
                name: "CreatedById",
                table: "Entries");

            migrationBuilder.DropColumn(
                name: "WorldId",
                table: "Entries");

            migrationBuilder.CreateIndex(
                name: "IX_Entries_EntryTypeId_Name",
                table: "Entries",
                columns: new[] { "EntryTypeId", "Name" },
                unique: true);
        }
    }
}
