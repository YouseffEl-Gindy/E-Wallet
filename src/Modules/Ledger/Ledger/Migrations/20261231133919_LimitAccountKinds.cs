using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EWallet.Ledger.Migrations
{
    /// <inheritdoc />
    internal partial class LimitAccountKinds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_Accounts_Kind",
                schema: "ledger",
                table: "Accounts",
                sql: "[Kind] IN (1, 2)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Accounts_Kind",
                schema: "ledger",
                table: "Accounts");
        }
    }
}
