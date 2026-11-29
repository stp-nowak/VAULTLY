using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vaultly.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261129154116_AddTwoFactorSettings : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "TwoFactorConfirmations",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                FailedAttempts = table.Column<int>(type: "integer", nullable: false),
                ActiveMethod = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                ConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TwoFactorConfirmations", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TwoFactorSetups",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                Method = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                State = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ResendAvailableAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                FailedAttempts = table.Column<int>(type: "integer", nullable: false),
                CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TwoFactorSetups", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "TwoFactorConfirmationSteps",
            columns: table => new
            {
                Method = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                ConfirmationId = table.Column<Guid>(type: "uuid", nullable: false),
                State = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                StartedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ResendAvailableAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TwoFactorConfirmationSteps", x => new { x.ConfirmationId, x.Method });
                table.ForeignKey(
                    name: "FK_TwoFactorConfirmationSteps_TwoFactorConfirmations_Confirmat~",
                    column: x => x.ConfirmationId,
                    principalTable: "TwoFactorConfirmations",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_TwoFactorConfirmations_UserId_SessionId_CreatedAt",
            table: "TwoFactorConfirmations",
            columns: new[] { "UserId", "SessionId", "CreatedAt" });

        migrationBuilder.CreateIndex(
            name: "IX_TwoFactorSetups_UserId_Method",
            table: "TwoFactorSetups",
            columns: new[] { "UserId", "Method" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "TwoFactorConfirmationSteps");

        migrationBuilder.DropTable(
            name: "TwoFactorSetups");

        migrationBuilder.DropTable(
            name: "TwoFactorConfirmations");
    }
}
