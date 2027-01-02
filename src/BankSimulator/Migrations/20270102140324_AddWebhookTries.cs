using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EWallet.BankSimulator.Migrations
{
    /// <inheritdoc />
    internal partial class AddWebhookTries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "WebhookResult",
                schema: "bank_simulator",
                table: "Requests",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "WebhookTriedAt",
                schema: "bank_simulator",
                table: "Requests",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Requests_WebhookResult",
                schema: "bank_simulator",
                table: "Requests",
                sql: "[WebhookResult] IS NULL OR ([WebhookTriedAt] IS NOT NULL AND [WebhookResult] IN (1, 2, 3))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Requests_WebhookTriedAt",
                schema: "bank_simulator",
                table: "Requests",
                sql: "[WebhookTriedAt] IS NULL OR ([Scenario] IN (3, 4) AND [WebhookTriedAt] > [FinalAt])");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Requests_WebhookResult",
                schema: "bank_simulator",
                table: "Requests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Requests_WebhookTriedAt",
                schema: "bank_simulator",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "WebhookResult",
                schema: "bank_simulator",
                table: "Requests");

            migrationBuilder.DropColumn(
                name: "WebhookTriedAt",
                schema: "bank_simulator",
                table: "Requests");
        }
    }
}
