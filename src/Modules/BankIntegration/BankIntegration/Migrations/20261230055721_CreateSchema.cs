using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EWallet.BankIntegration.Migrations
{
    /// <inheritdoc />
    internal partial class CreateSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "bank");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The schema stays: it also holds this module's migrations history table.
        }
    }
}
