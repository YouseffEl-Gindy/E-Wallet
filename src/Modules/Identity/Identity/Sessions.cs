using EWallet.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EWallet.Identity;

/// <summary>Logs users in and out, and counts wrong passwords (PRD-007 AU-10).</summary>
internal sealed class Sessions(IdentityDbContext database, SignInManager<User> signIn, UnitOfWork unitOfWork)
{
    /// <param name="phoneNumber">In its standard form, 01XXXXXXXXX.</param>
    /// <param name="password">As the customer typed it.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<SignInResult> LogInAsync(string phoneNumber, string password, CancellationToken cancellationToken)
    {
        User? user = null;
        var result = SignInResult.Failed;
        await unitOfWork.ExecuteAsync(async () =>
        {
            user = await LoadAndLockAsync(phoneNumber, cancellationToken);
            result = user is null
                ? SignInResult.Failed
                : await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        }, cancellationToken);

        if (user is not null && result.Succeeded)
        {
            // Not persistent: the browser forgets the cookie when it is closed (TDR-013).
            await signIn.SignInAsync(user, isPersistent: false);
        }

        return result;
    }

    /// <summary>
    /// Ends all the sessions of this user, on every device. Deleting the cookie isn't enough: a copy of it, or an answer
    /// that is still on its way to the browser, would bring the session back.
    /// </summary>
    public async Task LogOutAsync(string userName)
    {
        // It can't be cancelled: someone who closes the page right after the click must be logged out too.
        await unitOfWork.ExecuteAsync(async () =>
        {
            if (await LoadAndLockAsync(userName, CancellationToken.None) is { } user)
            {
                // Every session carries the old stamp, and every request compares it with the saved one.
                (await signIn.UserManager.UpdateSecurityStampAsync(user)).ThrowIfFailed();
            }
        }, CancellationToken.None);

        await signIn.SignOutAsync();
    }

    /// <summary>
    /// The lock makes changes to the same user wait for each other. Without it, many wrong passwords sent at the same
    /// moment would count as one, and someone could guess far more than 5 times.
    /// </summary>
    private Task<User?> LoadAndLockAsync(string userName, CancellationToken cancellationToken)
    {
        var normalizedName = signIn.UserManager.NormalizeName(userName);
        return database.Users
            .FromSql($"SELECT * FROM [identity].[AspNetUsers] WITH (UPDLOCK) WHERE [NormalizedUserName] = {normalizedName}")
            .SingleOrDefaultAsync(cancellationToken);
    }
}
