using EWallet.Shared;
using EWallet.Wallets.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EWallet.Identity;

internal enum SignUpResult
{
    Created,
    PhoneNumberUsed,
    NationalIdUsed,
}

/// <summary>Creates a customer, the wallet and its ledger account together, or nothing (architecture §9).</summary>
internal sealed class SignUp(IdentityDbContext database, UserManager<User> users, IWallets wallets, UnitOfWork unitOfWork)
{
    /// <param name="phoneNumber">In its standard form, 01XXXXXXXXX.</param>
    /// <param name="nationalId">14 digits.</param>
    /// <param name="password">At least 8 characters, and not only spaces.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<SignUpResult> ExecuteAsync(
        string phoneNumber, string nationalId, string password, CancellationToken cancellationToken)
    {
        if (await FindUsedAsync(phoneNumber, nationalId, cancellationToken) is { } used)
        {
            return used;
        }

        try
        {
            await unitOfWork.ExecuteAsync(async () =>
            {
                var user = new User { UserName = phoneNumber, NationalId = nationalId };
                Require(await users.CreateAsync(user, password));
                Require(await users.AddToRoleAsync(user, RoleNames.Customer));
                await wallets.CreateAsync(phoneNumber, cancellationToken);
            }, cancellationToken);
            return SignUpResult.Created;
        }
        catch (Exception error) when (error is DbUpdateException or InvalidOperationException)
        {
            // Another sign-up with the same number may have been saved since the check above. The unique indexes
            // refused this one then, and nothing of it is saved.
            if (await FindUsedAsync(phoneNumber, nationalId, cancellationToken) is { } usedNow)
            {
                return usedNow;
            }

            throw;
        }
    }

    private static void Require(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"The user wasn't saved: {string.Join(", ", result.Errors.Select(error => error.Code))}.");
        }
    }

    private async Task<SignUpResult?> FindUsedAsync(string phoneNumber, string nationalId, CancellationToken cancellationToken)
    {
        if (await users.FindByNameAsync(phoneNumber) is not null)
        {
            return SignUpResult.PhoneNumberUsed;
        }

        return await database.Users.AnyAsync(user => user.NationalId == nationalId, cancellationToken)
            ? SignUpResult.NationalIdUsed
            : null;
    }
}
