using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EWallet.Transactions.Migrations
{
    /// <inheritdoc />
    internal partial class AddTransactions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "transactions");

            migrationBuilder.CreateTable(
                name: "Transactions",
                schema: "transactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WalletId = table.Column<long>(type: "bigint", nullable: false),
                    RecipientWalletId = table.Column<long>(type: "bigint", nullable: true),
                    Type = table.Column<int>(type: "int", nullable: false),
                    AmountMinor = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    IdempotencyKey = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    FinishedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Transactions", x => x.Id);
                    table.CheckConstraint("CK_Transactions_AmountMinor", "[AmountMinor] > 0");
                    table.CheckConstraint("CK_Transactions_RecipientWalletId", "([Type] = 3 AND [RecipientWalletId] IS NOT NULL AND [RecipientWalletId] <> [WalletId]) OR ([Type] <> 3 AND [RecipientWalletId] IS NULL)");
                    table.CheckConstraint("CK_Transactions_Status", "[Status] IN (1, 2, 3)");
                    table.CheckConstraint("CK_Transactions_Type", "[Type] IN (1, 2, 3)");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_WalletId_IdempotencyKey",
                schema: "transactions",
                table: "Transactions",
                columns: new[] { "WalletId", "IdempotencyKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Transactions",
                schema: "transactions");
        }
    }
}
