using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EWallet.Transactions.Migrations
{
    /// <inheritdoc />
    internal partial class AddBranchAndBankReference : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BankReference",
                schema: "transactions",
                table: "Transactions",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "BranchId",
                schema: "transactions",
                table: "Transactions",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Transactions_BranchId",
                schema: "transactions",
                table: "Transactions",
                sql: "([Type] = 3 AND [BranchId] IS NULL) OR ([Type] <> 3 AND [BranchId] IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Transactions_BranchId",
                schema: "transactions",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "BankReference",
                schema: "transactions",
                table: "Transactions");

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "transactions",
                table: "Transactions");
        }
    }
}
