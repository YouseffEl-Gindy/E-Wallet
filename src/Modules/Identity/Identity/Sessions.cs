using EWallet.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EWallet.Identity;

/// <summary>Logs users in and out, and counts wrong passwords (PRD-007 AU-10).</summary>
internal sealed class Sessions(IdentityDbContext database, SignInManager<User> signIn, UnitOfWork unitOfWork)
{
    /// <param name="userName">A phone number in its standard form, a branch code, or the admin's user name.</param>
    /// <param name="password">As the user typed it.</param>
    /// <param name="roles">Who may use this login. Anyone else gets the same answer as an unknown user (PRD-007 AC-AU-13).</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<LogInResult> LogInAsync(
        string userName, string password, string[] roles, CancellationToken cancellationToken)
    {
        User? user = null;
        var result = LogInResult.WrongCredentials;
        await unitOfWork.ExecuteAsync(async () =>
        {
            user = await database.LoadAndLockUserAsync(signIn.UserManager, userName, cancellationToken);
            result = user is null || !(await signIn.UserManager.GetRolesAsync(user)).Any(roles.Contains)
                ? LogInResult.WrongCredentials
                : await CheckAsync(user, password, cancellationToken);
        }, cancellationToken);

        if (user is not null && result == LogInResult.LoggedIn)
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
            if (await database.LoadAndLockUserAsync(signIn.UserManager, userName, CancellationToken.None) is { } user)
            {
                // Every session carries the old stamp, and every request compares it with the saved one.
                (await signIn.UserManager.UpdateSecurityStampAsync(user)).ThrowIfFailed();
            }
        }, CancellationToken.None);

        await signIn.SignOutAsync();
    }

    private async Task<LogInResult> CheckAsync(User user, string password, CancellationToken cancellationToken)
    {
        var check = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (!check.Succeeded)
        {
            return check.IsLockedOut ? LogInResult.Locked : LogInResult.WrongCredentials;
        }

        // Only after the right password, so a stranger doesn't learn which branches are disabled.
        return await database.Branches.AnyAsync(branch => branch.Id == user.Id && branch.IsDisabled, cancellationToken)
            ? LogInResult.BranchDisabled
            : LogInResult.LoggedIn;
    }
}
