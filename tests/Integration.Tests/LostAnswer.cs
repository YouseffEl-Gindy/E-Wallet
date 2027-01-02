using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace EWallet.Integration.Tests;

/// <summary>Everything of the next save is in the database, but the app gets an error.</summary>
public sealed class LostAnswer : SaveChangesInterceptor
{
    public bool IsNext { get; set; }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (!IsNext)
        {
            return ValueTask.FromResult(result);
        }

        IsNext = false;
        throw new TimeoutException("The answer to the save was lost.");
    }
}

/// <summary>Adds the <see cref="LostAnswer"/> to every DbContext of the app.</summary>
internal sealed class LostAnswerConfiguration<TContext>(LostAnswer lostAnswer) : IDbContextOptionsConfiguration<TContext>
    where TContext : DbContext
{
    public void Configure(IServiceProvider serviceProvider, DbContextOptionsBuilder optionsBuilder) =>
        optionsBuilder.AddInterceptors(lostAnswer);
}
