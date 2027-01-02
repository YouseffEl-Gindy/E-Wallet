using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EWallet.BankSimulator.Migrations
{
    /// <inheritdoc />
    internal partial class CreateBankRecords : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "bank_simulator");

            migrationBuilder.CreateTable(
                name: "Requests",
                schema: "bank_simulator",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Reference = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    AmountMinor = table.Column<long>(type: "bigint", nullable: false),
                    Scenario = table.Column<int>(type: "int", nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    FinalAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ChangedStatus = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Requests", x => x.Id);
                    table.CheckConstraint("CK_Requests_AmountMinor", "[AmountMinor] > 0");
                    table.CheckConstraint("CK_Requests_ChangedStatus", "[ChangedStatus] IN (1, 2, 3)");
                    table.CheckConstraint("CK_Requests_FinalAt", "([Scenario] IN (3, 4, 5) AND [FinalAt] IS NOT NULL) OR ([Scenario] NOT IN (3, 4, 5) AND [FinalAt] IS NULL)");
                    table.CheckConstraint("CK_Requests_Scenario", "[Scenario] BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_Requests_Type", "[Type] IN (1, 2)");
                });

            migrationBuilder.CreateTable(
                name: "Settings",
                schema: "bank_simulator",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Scenario = table.Column<int>(type: "int", nullable: false),
                    WebhookDelaySeconds = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Settings", x => x.Id);
                    table.CheckConstraint("CK_Settings_Id", "[Id] = 1");
                    table.CheckConstraint("CK_Settings_Scenario", "[Scenario] BETWEEN 1 AND 6");
                    table.CheckConstraint("CK_Settings_WebhookDelaySeconds", "[WebhookDelaySeconds] BETWEEN 0 AND 300");
                });

            migrationBuilder.InsertData(
                schema: "bank_simulator",
                table: "Settings",
                columns: new[] { "Id", "Scenario", "WebhookDelaySeconds" },
                values: new object[] { 1, 3, 5 });

            migrationBuilder.CreateIndex(
                name: "IX_Requests_Reference",
                schema: "bank_simulator",
                table: "Requests",
                column: "Reference",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Requests",
                schema: "bank_simulator");

            migrationBuilder.DropTable(
                name: "Settings",
                schema: "bank_simulator");
        }
    }
}
