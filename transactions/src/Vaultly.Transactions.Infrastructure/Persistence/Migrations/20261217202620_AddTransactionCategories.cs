using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Vaultly.Transactions.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddTransactionCategories : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Category",
            table: "Transactions",
            type: "character varying(30)",
            maxLength: 30,
            nullable: false,
            defaultValue: "other");

        migrationBuilder.AddColumn<string>(
            name: "CategorySource",
            table: "Transactions",
            type: "character varying(20)",
            maxLength: 20,
            nullable: false,
            defaultValue: "automatic");

        migrationBuilder.AddColumn<string>(
            name: "Counterparty",
            table: "Transactions",
            type: "character varying(200)",
            maxLength: 200,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "CounterpartyCategories",
            columns: table => new
            {
                OwnerId = table.Column<Guid>(type: "uuid", nullable: false),
                Counterparty = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Category = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CounterpartyCategories", x => new { x.OwnerId, x.Counterparty });
            });

        migrationBuilder.CreateIndex(
            name: "IX_Transactions_OwnerId_Counterparty",
            table: "Transactions",
            columns: new[] { "OwnerId", "Counterparty" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CounterpartyCategories");

        migrationBuilder.DropIndex(
            name: "IX_Transactions_OwnerId_Counterparty",
            table: "Transactions");

        migrationBuilder.DropColumn(
            name: "Category",
            table: "Transactions");

        migrationBuilder.DropColumn(
            name: "CategorySource",
            table: "Transactions");

        migrationBuilder.DropColumn(
            name: "Counterparty",
            table: "Transactions");
    }
}
