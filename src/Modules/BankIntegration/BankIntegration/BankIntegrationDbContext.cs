using Microsoft.EntityFrameworkCore;

namespace EWallet.BankIntegration;

internal sealed class BankIntegrationDbContext(DbContextOptions<BankIntegrationDbContext> options) : DbContext(options)
{
    public const string Schema = "bank";

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.HasDefaultSchema(Schema);
}
