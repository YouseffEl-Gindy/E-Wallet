using Microsoft.EntityFrameworkCore;

namespace EWallet.Reconciliation;

internal sealed class ReconciliationDbContext(DbContextOptions<ReconciliationDbContext> options) : DbContext(options)
{
    public const string Schema = "reconciliation";

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.HasDefaultSchema(Schema);
}
