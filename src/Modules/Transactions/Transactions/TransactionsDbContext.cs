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
                // A transfer has a recipient, who isn't the sender. The other types have none.
                table.HasCheckConstraint(
                    "CK_Transactions_RecipientWalletId",
                    $"([Type] = {(int)TransactionType.Transfer} AND [RecipientWalletId] IS NOT NULL AND [RecipientWalletId] <> [WalletId]) "
                    + $"OR ([Type] <> {(int)TransactionType.Transfer} AND [RecipientWalletId] IS NULL)");
            });
            transaction.Property(t => t.Id).ValueGeneratedNever();
            transaction.HasIndex(t => new { t.WalletId, t.IdempotencyKey }).IsUnique();
        });
    }
}
