using EWallet.Identity.Contracts;
using EWallet.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;

namespace EWallet.Identity;

/// <summary>Nobody can sign up as an admin, so the first one is created from the settings when the app starts (TDR-013).</summary>
internal sealed class FirstAdmin(IConfiguration settings, UserManager<User> users, UnitOfWork unitOfWork)
{
    private const string UserNameSetting = "Admin:UserName";
    private const string PasswordSetting = "Admin:Password";

    /// <summary>Does nothing if there is an admin: the settings aren't used any more then, and the password stays as it is.</summary>
    public async Task CreateIfMissingAsync()
    {
        if ((await users.GetUsersInRoleAsync(RoleNames.Admin)).Count > 0)
        {
            return;
        }

        var userName = Read(UserNameSetting);
        var password = Read(PasswordSetting);
        if (PhoneNumber.Normalize(userName) is not null)
        {
            throw Unusable(UserNameSetting, "It must not be a phone number, because that is a customer's user name.");
        }

        if (!PasswordRule.IsAccepted(password))
        {
            throw Unusable(PasswordSetting, PasswordRule.Message);
        }

        await unitOfWork.ExecuteAsync(async () =>
        {
            var admin = new User { UserName = userName };
            var result = await users.CreateAsync(admin, password);
            if (!result.Succeeded)
            {
                // The password was checked above, so the user name is what is wrong.
                throw Unusable(UserNameSetting, string.Join(" ", result.Errors.Select(error => error.Description)));
            }

            (await users.AddToRoleAsync(admin, RoleNames.Admin)).ThrowIfFailed();
        });
    }

    private string Read(string setting) => settings[setting] is { } value && !string.IsNullOrWhiteSpace(value)
        ? value
        : throw new InvalidOperationException($"There is no admin yet, and the setting '{setting}' is missing. See README.md.");

    private static InvalidOperationException Unusable(string setting, string reason) =>
        new($"The setting '{setting}' can't be used for the first admin. {reason} See README.md.");
}
