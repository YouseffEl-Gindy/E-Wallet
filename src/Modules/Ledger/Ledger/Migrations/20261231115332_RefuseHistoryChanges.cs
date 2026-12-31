using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EWallet.Ledger.Migrations
{
    /// <inheritdoc />
    internal partial class RefuseHistoryChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // "INSTEAD OF" runs in place of the change, so the refusal comes before any other check on the table.
            // EXEC is needed because CREATE TRIGGER must stand alone, also inside the IF of an idempotent script.
            foreach (var table in new[] { "JournalEntries", "EntryLines" })
            {
                migrationBuilder.Sql($"""
                    EXEC(N'CREATE TRIGGER [ledger].[TR_{table}_RefuseChanges] ON [ledger].[{table}] INSTEAD OF UPDATE, DELETE AS
                    THROW 50000, ''Journal entries are never changed or deleted. Post a new entry instead (BR-07).'', 1;');
                    """);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER [ledger].[TR_JournalEntries_RefuseChanges], [ledger].[TR_EntryLines_RefuseChanges];");
        }
    }
}
