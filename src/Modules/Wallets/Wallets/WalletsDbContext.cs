using Microsoft.EntityFrameworkCore;

namespace EWallet.Wallets;

internal sealed class WalletsDbContext(DbContextOptions<WalletsDbContext> options) : DbContext(options)
{
    public const string Schema = "wallets";

    public DbSet<Wallet> Wallets => Set<Wallet>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Wallet>(wallet =>
        {
            wallet.Property(w => w.PhoneNumber).HasMaxLength(11).IsUnicode(false);
            wallet.HasIndex(w => w.PhoneNumber).IsUnique();
            wallet.HasIndex(w => w.LedgerAccountId).IsUnique();
        });
    }
}
