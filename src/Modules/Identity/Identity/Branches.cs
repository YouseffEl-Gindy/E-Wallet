using EWallet.Identity.Contracts;
using EWallet.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EWallet.Identity;

internal sealed record BranchResponse(string Code, bool IsDisabled);

/// <summary>Adds, lists and disables branches. Only an admin may do this (PRD-007 §3).</summary>
internal sealed class Branches(IdentityDbContext database, UserManager<User> users, UnitOfWork unitOfWork)
{
    public Task<List<BranchResponse>> ListAsync(CancellationToken cancellationToken) =>
        (from branch in database.Branches
         join user in database.Users on branch.Id equals user.Id
         orderby user.NormalizedUserName
         select new BranchResponse(user.UserName!, branch.IsDisabled)).ToListAsync(cancellationToken);

    /// <summary>Creates the branch and its login together, or nothing. Returns false if the code is already used.</summary>
    public async Task<bool> AddAsync(string code, string password, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.ExecuteAsync(async () =>
            {
                var user = new User { UserName = code };
                (await users.CreateAsync(user, password)).ThrowIfFailed();
                (await users.AddToRoleAsync(user, RoleNames.Branch)).ThrowIfFailed();
                database.Branches.Add(new Branch { Id = user.Id });
                await database.SaveChangesAsync(cancellationToken);
            }, cancellationToken);
            return true;
        }
        catch (Exception error) when (error is DbUpdateException or InvalidOperationException)
        {
            // ASP.NET Core Identity or the unique index refused a used code, and nothing of this branch is saved.
            if (await users.FindByNameAsync(code) is not null)
            {
                return false;
            }

            throw;
        }
    }

    /// <summary>The branch can't log in any more, and its open sessions end. Returns false if there is no such branch.</summary>
    public async Task<bool> DisableAsync(string code, CancellationToken cancellationToken)
    {
        var found = false;
        await unitOfWork.ExecuteAsync(async () =>
        {
            var user = await database.LoadAndLockUserAsync(users, code, cancellationToken);
            var branch = user is null ? null : await database.Branches.FindAsync([user.Id], cancellationToken);
            found = branch is not null;
            if (user is not null && branch is not null)
            {
                branch.IsDisabled = true;
                await database.SaveChangesAsync(cancellationToken);
                // Every session carries the old stamp, so it ends at its next request.
                (await users.UpdateSecurityStampAsync(user)).ThrowIfFailed();
            }
        }, cancellationToken);
        return found;
    }
}
