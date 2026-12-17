using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vaultly.Transactions.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddStatementImports : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "BankReference",
            table: "Transactions",
            type: "character varying(64)",
            maxLength: 64,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "CounterpartyAccount",
            table: "Transactions",
            type: "character varying(26)",
            maxLength: 26,
            nullable: true);

        migrationBuilder.AddColumn<Guid>(
            name: "ImportId",
            table: "Transactions",
            type: "uuid",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "Source",
            table: "Transactions",
            type: "character varying(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "manual");

        migrationBuilder.AddColumn<string>(
            name: "Title",
            table: "Transactions",
            type: "character varying(300)",
            maxLength: 300,
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "TransactedOn",
            table: "Transactions",
            type: "date",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "StatementImports",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                AccountId = table.Column<Guid>(type: "uuid", nullable: false),
                Currency = table.Column<string>(type: "character(3)", fixedLength: true, maxLength: 3, nullable: false),
                Format = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                From = table.Column<DateOnly>(type: "date", nullable: false),
                To = table.Column<DateOnly>(type: "date", nullable: false),
                TransactionCount = table.Column<int>(type: "integer", nullable: false),
                Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                PendingStepId = table.Column<Guid>(type: "uuid", nullable: true),
                DeclineReason = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                ImportedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_StatementImports", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Transactions_AccountId_BankReference",
            table: "Transactions",
            columns: new[] { "AccountId", "BankReference" },
            unique: true,
            filter: "\"BankReference\" IS NOT NULL AND \"Status\" <> 'deleted'");

        migrationBuilder.CreateIndex(
            name: "IX_Transactions_ImportId",
            table: "Transactions",
            column: "ImportId");

        migrationBuilder.CreateIndex(
            name: "IX_StatementImports_OwnerId_ImportedAt",
            table: "StatementImports",
            columns: new[] { "OwnerId", "ImportedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "StatementImports");

        migrationBuilder.DropIndex(
            name: "IX_Transactions_AccountId_BankReference",
            table: "Transactions");

        migrationBuilder.DropIndex(
            name: "IX_Transactions_ImportId",
            table: "Transactions");

        migrationBuilder.DropColumn(
            name: "BankReference",
            table: "Transactions");

        migrationBuilder.DropColumn(
            name: "CounterpartyAccount",
            table: "Transactions");

        migrationBuilder.DropColumn(
            name: "ImportId",
            table: "Transactions");

        migrationBuilder.DropColumn(
            name: "Source",
            table: "Transactions");

        migrationBuilder.DropColumn(
            name: "Title",
            table: "Transactions");

        migrationBuilder.DropColumn(
            name: "TransactedOn",
            table: "Transactions");
    }
}
