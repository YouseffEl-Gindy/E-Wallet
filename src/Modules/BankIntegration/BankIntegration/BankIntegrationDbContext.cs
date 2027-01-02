using EWallet.BankIntegration.Contracts;
using Microsoft.EntityFrameworkCore;

namespace EWallet.BankIntegration;

internal sealed class BankIntegrationDbContext(DbContextOptions<BankIntegrationDbContext> options) : DbContext(options)
{
    public const string Schema = "bank";

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<OutboxMessage>(message =>
        {
            message.ToTable("OutboxMessages", table =>
            {
                table.HasCheckConstraint("CK_OutboxMessages_Type", $"[Type] IN ({(int)BankRequestType.Deposit}, {(int)BankRequestType.Withdrawal})");
                table.HasCheckConstraint("CK_OutboxMessages_AmountMinor", "[AmountMinor] > 0");
                table.HasCheckConstraint(
                    "CK_OutboxMessages_Status",
                    $"[Status] IN ({(int)OutboxStatus.Pending}, {(int)OutboxStatus.Sent}, {(int)OutboxStatus.Abandoned})");
                table.HasCheckConstraint("CK_OutboxMessages_Attempts", "[Attempts] >= 0");
                table.HasCheckConstraint(
                    "CK_OutboxMessages_SentAt",
                    $"([Status] = {(int)OutboxStatus.Sent} AND [SentAt] IS NOT NULL) OR ([Status] <> {(int)OutboxStatus.Sent} AND [SentAt] IS NULL)");
            });
            message.HasIndex(m => m.TransactionId).IsUnique();
        });
    }
}
