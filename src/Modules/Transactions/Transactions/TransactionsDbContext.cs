using Microsoft.EntityFrameworkCore;

namespace EWallet.Transactions;

internal sealed class TransactionsDbContext(DbContextOptions<TransactionsDbContext> options) : DbContext(options)
{
    public const string Schema = "transactions";

    public DbSet<Transaction> Transactions => Set<Transaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Transaction>(transaction =>
        {
            transaction.ToTable("Transactions", table =>
            {
                table.HasCheckConstraint("CK_Transactions_AmountMinor", "[AmountMinor] > 0");
                table.HasCheckConstraint(
                    "CK_Transactions_Type",
                    $"[Type] IN ({(int)TransactionType.TopUp}, {(int)TransactionType.Withdrawal}, {(int)TransactionType.Transfer})");
                table.HasCheckConstraint(
                    "CK_Transactions_Status",
                    $"[Status] IN ({(int)TransactionStatus.Pending}, {(int)TransactionStatus.Completed}, {(int)TransactionStatus.Failed})");
                // A Failed transaction has a reason, and no other one has. IN alone would accept a missing reason.
                table.HasCheckConstraint(
                    "CK_Transactions_FailureReason",
                    $"([Status] = {(int)TransactionStatus.Failed} AND [FailureReason] IS NOT NULL AND [FailureReason] IN "
                    + $"({(int)FailureReason.DeclinedByBank}, {(int)FailureReason.BankUnreachable}, {(int)FailureReason.TechnicalError})) "
                    + $"OR ([Status] <> {(int)TransactionStatus.Failed} AND [FailureReason] IS NULL)");
                // A transfer has a recipient, who isn't the sender. The other types have none.
                table.HasCheckConstraint(
                    "CK_Transactions_RecipientWalletId",
                    $"([Type] = {(int)TransactionType.Transfer} AND [RecipientWalletId] IS NOT NULL AND [RecipientWalletId] <> [WalletId]) "
                    + $"OR ([Type] <> {(int)TransactionType.Transfer} AND [RecipientWalletId] IS NULL)");
                table.HasCheckConstraint(
                    "CK_Transactions_BranchId",
                    $"([Type] = {(int)TransactionType.Transfer} AND [BranchId] IS NULL) "
                    + $"OR ([Type] <> {(int)TransactionType.Transfer} AND [BranchId] IS NOT NULL)");
            });
            transaction.Property(t => t.Id).ValueGeneratedNever();
            transaction.Property(t => t.BankReference).HasMaxLength(100);
            transaction.HasIndex(t => new { t.WalletId, t.IdempotencyKey }).IsUnique();
            // For the transfers that a customer received. The index above finds the customer's own operations.
            transaction.HasIndex(t => t.RecipientWalletId);
        });
    }
}
