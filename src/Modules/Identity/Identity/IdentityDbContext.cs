using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EWallet.Identity;

internal sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options)
    : IdentityDbContext<User, IdentityRole<long>, long>(options)
{
    public const string Schema = "identity";

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.NationalId).HasMaxLength(14).IsUnicode(false);
            user.HasIndex(u => u.NationalId).IsUnique();
        });

        // The stamp is random by default. The model would then differ from its migration at every start, and the app would stop.
        modelBuilder.Entity<IdentityRole<long>>().HasData(new IdentityRole<long>
        {
            Id = 1, Name = RoleNames.Customer, NormalizedName = RoleNames.Customer.ToUpperInvariant(), ConcurrencyStamp = RoleNames.Customer,
        });
    }
}
