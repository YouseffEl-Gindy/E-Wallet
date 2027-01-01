using System.Text;
using EWallet.Identity.Contracts;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EWallet.Identity;

internal sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options)
    : IdentityDbContext<User, IdentityRole<long>, long>(options)
{
    public const string Schema = "identity";

    public DbSet<Branch> Branches => Set<Branch>();

    /// <summary>
    /// Changes to one user wait for each other until the caller's unit of work ends. Without this lock, many wrong
    /// passwords sent at the same moment would count as one, and someone could guess far more than 5 times.
    /// </summary>
    public async Task<User?> LoadAndLockUserAsync(UserManager<User> users, string userName, CancellationToken cancellationToken)
    {
        // ASP.NET Core Identity accepts only ASCII user names, so no user has another one. NormalizeName fails on some of them.
        if (!Ascii.IsValid(userName))
        {
            return null;
        }

        var normalizedName = users.NormalizeName(userName);
        return await Users.FromSql($"SELECT * FROM [identity].[AspNetUsers] WITH (UPDLOCK) WHERE [NormalizedUserName] = {normalizedName}")
            .SingleOrDefaultAsync(cancellationToken);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.NationalId).HasMaxLength(14).IsUnicode(false);
            user.HasIndex(u => u.NationalId).IsUnique();
        });

        modelBuilder.Entity<Branch>(branch =>
        {
            branch.Property(b => b.Id).ValueGeneratedNever();
            branch.HasOne<User>().WithOne().HasForeignKey<Branch>(b => b.Id);
        });

        modelBuilder.Entity<IdentityRole<long>>().HasData(Role(1, RoleNames.Customer), Role(2, RoleNames.Branch), Role(3, RoleNames.Admin));
    }

    // The stamp is random by default. The model would then differ from its migration at every start, and the app would stop.
    private static IdentityRole<long> Role(long id, string name) =>
        new() { Id = id, Name = name, NormalizedName = name.ToUpperInvariant(), ConcurrencyStamp = name };
}
