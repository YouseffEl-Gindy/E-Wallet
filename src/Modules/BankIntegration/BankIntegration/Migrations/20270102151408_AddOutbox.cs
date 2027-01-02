using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EWallet.BankIntegration.Migrations
{
    /// <inheritdoc />
    internal partial class AddOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "bank");

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                schema: "bank",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TransactionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    AmountMinor = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    LastError = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessages", x => x.Id);
                    table.CheckConstraint("CK_OutboxMessages_AmountMinor", "[AmountMinor] > 0");
                    table.CheckConstraint("CK_OutboxMessages_Attempts", "[Attempts] >= 0");
                    table.CheckConstraint("CK_OutboxMessages_SentAt", "([Status] = 2 AND [SentAt] IS NOT NULL) OR ([Status] <> 2 AND [SentAt] IS NULL)");
                    table.CheckConstraint("CK_OutboxMessages_Status", "[Status] IN (1, 2, 3)");
                    table.CheckConstraint("CK_OutboxMessages_Type", "[Type] IN (1, 2)");
                });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxMessages_TransactionId",
                schema: "bank",
                table: "OutboxMessages",
                column: "TransactionId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OutboxMessages",
                schema: "bank");
        }
    }
}
