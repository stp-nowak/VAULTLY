using System;

using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Vaultly.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261129001812_AddTwoFactorSignIn : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "DefaultTwoFactorMethod",
            table: "Users",
            type: "character varying(30)",
            maxLength: 30,
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "SecondFactorVerified",
            table: "Sessions",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "TwoFactorTrustedUntil",
            table: "KnownDevices",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "DataProtectionKeys",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                FriendlyName = table.Column<string>(type: "text", nullable: true),
                Xml = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DataProtectionKeys", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TwoFactorChallenges",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                AuthorizationRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                AuthMethod = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                TokenHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                FailedAttempts = table.Column<int>(type: "integer", nullable: false),
                ActiveMethod = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                PassedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TwoFactorChallenges", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "UserRecoveryCodes",
            columns: table => new
            {
                Hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                UsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserRecoveryCodes", x => new { x.UserId, x.Hash });
                table.ForeignKey(
                    name: "FK_UserRecoveryCodes_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "UserTwoFactorCredentials",
            columns: table => new
            {
                Method = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                EnabledAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                State = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_UserTwoFactorCredentials", x => new { x.UserId, x.Method });
                table.ForeignKey(
                    name: "FK_UserTwoFactorCredentials_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TwoFactorChallengeSteps",
            columns: table => new
            {
                Method = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                ChallengeId = table.Column<Guid>(type: "uuid", nullable: false),
                State = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ResendAvailableAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TwoFactorChallengeSteps", x => new { x.ChallengeId, x.Method });
                table.ForeignKey(
                    name: "FK_TwoFactorChallengeSteps_TwoFactorChallenges_ChallengeId",
                    column: x => x.ChallengeId,
                    principalTable: "TwoFactorChallenges",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_TwoFactorChallenges_ExpiresAt",
            table: "TwoFactorChallenges",
            column: "ExpiresAt");

        migrationBuilder.CreateIndex(
            name: "IX_TwoFactorChallenges_TokenHash",
            table: "TwoFactorChallenges",
            column: "TokenHash",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "DataProtectionKeys");

        migrationBuilder.DropTable(
            name: "TwoFactorChallengeSteps");

        migrationBuilder.DropTable(
            name: "UserRecoveryCodes");

        migrationBuilder.DropTable(
            name: "UserTwoFactorCredentials");

        migrationBuilder.DropTable(
            name: "TwoFactorChallenges");

        migrationBuilder.DropColumn(
            name: "DefaultTwoFactorMethod",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "SecondFactorVerified",
            table: "Sessions");

        migrationBuilder.DropColumn(
            name: "TwoFactorTrustedUntil",
            table: "KnownDevices");
    }
}
