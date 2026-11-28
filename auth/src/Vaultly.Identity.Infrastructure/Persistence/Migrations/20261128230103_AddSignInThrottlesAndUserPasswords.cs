using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vaultly.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddSignInThrottlesAndUserPasswords : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "KnownDevices",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                TokenHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                LastUsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_KnownDevices", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "SignInThrottles",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                SourceKind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                SourceKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                FailedCount = table.Column<int>(type: "integer", nullable: false),
                LockedUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SignInThrottles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "UserPasswords",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Hash = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                SetAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserPasswords", x => x.UserId);
                table.ForeignKey(
                    name: "FK_UserPasswords_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_KnownDevices_UserId_TokenHash",
            table: "KnownDevices",
            columns: new[] { "UserId", "TokenHash" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_SignInThrottles_UserId_SourceKind_SourceKey",
            table: "SignInThrottles",
            columns: new[] { "UserId", "SourceKind", "SourceKey" },
            unique: true);

        // Existing passwords move to their own table before the column goes; when they were set is not known.
        migrationBuilder.Sql(
            """
            INSERT INTO "UserPasswords" ("UserId", "Hash", "SetAt")
            SELECT "Id", "PasswordHash", "CreatedAt" FROM "Users" WHERE "PasswordHash" IS NOT NULL;
            """);

        migrationBuilder.DropColumn(
            name: "FailedSignInCount",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "LockedUntil",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "PasswordHash",
            table: "Users");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "KnownDevices");

        migrationBuilder.DropTable(
            name: "SignInThrottles");

        migrationBuilder.AddColumn<int>(
            name: "FailedSignInCount",
            table: "Users",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "LockedUntil",
            table: "Users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "PasswordHash",
            table: "Users",
            type: "character varying(512)",
            maxLength: 512,
            nullable: true);

        migrationBuilder.Sql(
            """
            UPDATE "Users" SET "PasswordHash" = p."Hash" FROM "UserPasswords" p WHERE p."UserId" = "Users"."Id";
            """);

        migrationBuilder.DropTable(
            name: "UserPasswords");
    }
}
