using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EWallet.Transactions.Migrations
{
    /// <inheritdoc />
    internal partial class AddFailureReason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FailureReason",
                schema: "transactions",
                table: "Transactions",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Transactions_RecipientWalletId",
                schema: "transactions",
                table: "Transactions",
                column: "RecipientWalletId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_FailureReason",
                schema: "transactions",
                table: "Transactions",
                sql: "([Status] = 3 AND [FailureReason] IS NOT NULL AND [FailureReason] IN (1, 2, 3)) OR ([Status] <> 3 AND [FailureReason] IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Transactions_RecipientWalletId",
                schema: "transactions",
                table: "Transactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_FailureReason",
                schema: "transactions",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "FailureReason",
                schema: "transactions",
                table: "Transactions");
        }
    }
}
