using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EWallet.Ledger.Migrations
{
    /// <inheritdoc />
    internal partial class AddHolds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "HeldAmount",
                schema: "ledger",
                table: "Accounts",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "Holds",
                schema: "ledger",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    AccountId = table.Column<long>(type: "bigint", nullable: false),
                    TransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AmountMinor = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Holds", x => x.Id);
                    table.CheckConstraint("CK_Holds_AmountMinor", "[AmountMinor] > 0");
                    table.CheckConstraint("CK_Holds_Status", "[Status] IN (1, 2, 3)");
                    table.ForeignKey(
                        name: "FK_Holds_Accounts_AccountId",
                        column: x => x.AccountId,
                        principalSchema: "ledger",
                        principalTable: "Accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.UpdateData(
                schema: "ledger",
                table: "Accounts",
                keyColumn: "Id",
                keyValue: 1L,
                column: "HeldAmount",
                value: 0L);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Accounts_Available",
                schema: "ledger",
                table: "Accounts",
                sql: "[Kind] <> 2 OR [Balance] - [HeldAmount] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Accounts_HeldAmount",
                schema: "ledger",
                table: "Accounts",
                sql: "[HeldAmount] >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_Holds_AccountId",
                schema: "ledger",
                table: "Holds",
                column: "AccountId");

            migrationBuilder.CreateIndex(
                name: "IX_Holds_TransactionId",
                schema: "ledger",
                table: "Holds",
                column: "TransactionId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Holds",
                schema: "ledger");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Accounts_Available",
                schema: "ledger",
                table: "Accounts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Accounts_HeldAmount",
                schema: "ledger",
                table: "Accounts");

            migrationBuilder.DropColumn(
                name: "HeldAmount",
                schema: "ledger",
                table: "Accounts");
        }
    }
}
