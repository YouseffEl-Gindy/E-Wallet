using EWallet.Ledger.Contracts;
using Microsoft.EntityFrameworkCore;

namespace EWallet.Ledger;

internal sealed class LedgerDbContext(DbContextOptions<LedgerDbContext> options) : DbContext(options)
{
    public const string Schema = "ledger";

    public DbSet<Account> Accounts => Set<Account>();

    public DbSet<Hold> Holds => Set<Hold>();

    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RefuseChangedHistory();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        RefuseChangedHistory();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Account>(account =>
        {
            account.ToTable("Accounts", table =>
            {
                table.HasCheckConstraint("CK_Accounts_Kind", $"[Kind] IN ({(int)AccountKind.Asset}, {(int)AccountKind.Liability})");
                table.HasCheckConstraint("CK_Accounts_HeldAmount", "[HeldAmount] >= 0");
                table.HasCheckConstraint("CK_Accounts_Available", $"[Kind] <> {(int)AccountKind.Liability} OR [Balance] - [HeldAmount] >= 0");
            });

            // There is one company bank account, and it is the only asset (TDR-005).
            account.HasIndex(a => a.Kind).IsUnique().HasFilter($"[Kind] = {(int)AccountKind.Asset}");
            account.HasData(new Account { Id = ILedger.CompanyBankAccountId, Kind = AccountKind.Asset });
        });

        modelBuilder.Entity<Hold>(hold =>
        {
            hold.ToTable("Holds", table =>
            {
                table.HasCheckConstraint("CK_Holds_AmountMinor", "[AmountMinor] > 0");
                table.HasCheckConstraint(
                    "CK_Holds_Status", $"[Status] IN ({(int)HoldStatus.Active}, {(int)HoldStatus.Captured}, {(int)HoldStatus.Released})");
            });
            hold.HasIndex(h => h.TransactionId).IsUnique();
            hold.HasOne<Account>().WithMany().HasForeignKey(h => h.AccountId).OnDelete(DeleteBehavior.Restrict);
        });

        // The triggers are created in a migration. They refuse every change to history, also one that skips SaveChanges
        // (BR-07). EF Core must know about them, because it saves differently to a table with a trigger.
        modelBuilder.Entity<JournalEntry>(entry =>
        {
            entry.ToTable("JournalEntries", table => table.HasTrigger("TR_JournalEntries_RefuseChanges"));
            entry.HasMany(e => e.Lines).WithOne().HasForeignKey(line => line.JournalEntryId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EntryLine>(line =>
        {
            line.ToTable("EntryLines", table =>
            {
                table.HasTrigger("TR_EntryLines_RefuseChanges");
                table.HasCheckConstraint("CK_EntryLines_AmountMinor", "[AmountMinor] > 0");
                table.HasCheckConstraint("CK_EntryLines_Side", $"[Side] IN ({(int)EntrySide.Debit}, {(int)EntrySide.Credit})");
            });
            line.HasOne<Account>().WithMany().HasForeignKey(l => l.AccountId).OnDelete(DeleteBehavior.Restrict);
        });
    }

    private void RefuseChangedHistory()
    {
        if (ChangeTracker.Entries().Any(entry =>
            entry.Entity is JournalEntry or EntryLine && entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Journal entries are never changed or deleted. Post a new entry instead (BR-07).");
        }
    }
}
