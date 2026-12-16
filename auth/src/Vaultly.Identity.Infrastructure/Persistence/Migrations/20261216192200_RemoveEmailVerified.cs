using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vaultly.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261216192200_RemoveEmailVerified : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Password accounts registered before registration links may belong to someone who does not own the email.
        // Their password and sessions go; the owner gets in with a password reset or a provider.
        migrationBuilder.Sql("""
            UPDATE "RefreshTokens" SET "RevokedAt" = now()
            WHERE "RevokedAt" IS NULL
              AND "SessionId" IN (SELECT s."Id" FROM "Sessions" s JOIN "Users" u ON u."Id" = s."UserId" WHERE NOT u."EmailVerified");
            UPDATE "Sessions" SET "IsRevoked" = TRUE, "RevokedAt" = now()
            WHERE NOT "IsRevoked" AND "UserId" IN (SELECT "Id" FROM "Users" WHERE NOT "EmailVerified");
            DELETE FROM "UserPasswords" WHERE "UserId" IN (SELECT "Id" FROM "Users" WHERE NOT "EmailVerified");
            """);

        migrationBuilder.DropColumn(
            name: "EmailVerified",
            table: "Users");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "EmailVerified",
            table: "Users",
            type: "boolean",
            nullable: false,
            defaultValue: true);
    }
}
