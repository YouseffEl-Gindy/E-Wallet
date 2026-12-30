using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EWallet.Transactions.Migrations
{
    /// <inheritdoc />
    internal partial class CreateSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "transactions");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The schema stays: it also holds this module's migrations history table.
        }
    }
}
