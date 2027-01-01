using System.Net;

namespace EWallet.Integration.Tests;

public sealed class FirstAdminTests
{
    private const string Admins = """
        SELECT u.UserName FROM [identity].AspNetUsers u
        JOIN [identity].AspNetUserRoles ur ON ur.UserId = u.Id JOIN [identity].AspNetRoles r ON r.Id = ur.RoleId
        WHERE r.Name = 'Admin'
        """;

    [Fact(DisplayName = "T006-AC-01: the first start creates one admin, and later starts create no other and keep the password")]
    public async Task Creates_one_admin()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using (var first = new WalletApp(database.ConnectionString))
        {
            using var browser = first.CreateBrowser();
            Assert.Equal(HttpStatusCode.NoContent, (await browser.LogInAsStaffAsync(WalletApp.AdminName, WalletApp.AdminPassword)).StatusCode);
            await browser.AssertLoggedInAsync(WalletApp.AdminName, "Admin");
        }

        // Another password, another name, and no settings at all: the admin exists, so they aren't used any more.
        foreach (var (name, password) in new[] { (WalletApp.AdminName, "another-password"), ("another-admin", "another-password"), (null, null) })
        {
            await using var later = new WalletApp(database.ConnectionString) { AdminNameSetting = name, AdminPasswordSetting = password };
            using var browser = later.CreateBrowser();
            Assert.Equal(HttpStatusCode.Unauthorized, (await browser.LogInAsStaffAsync(WalletApp.AdminName, "another-password")).StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, (await browser.LogInAsStaffAsync(WalletApp.AdminName, WalletApp.AdminPassword)).StatusCode);
            Assert.Equal([WalletApp.AdminName], await database.QueryAsync(Admins));
        }
    }

    [Theory(DisplayName = "T006-AC-02: without a usable admin setting on an empty database the app doesn't start, and the error names it")]
    [InlineData(null, "long-enough", "Admin:UserName")]
    [InlineData(" ", "long-enough", "Admin:UserName")]
    [InlineData("head-office", null, "Admin:Password")]
    [InlineData("head-office", "", "Admin:Password")]
    [InlineData("head-office", "7-chars", "Admin:Password")]
    [InlineData("head office", "long-enough", "Admin:UserName")]
    [InlineData("01012345678", "long-enough", "Admin:UserName")]
    public async Task Missing_setting_stops_startup(string? name, string? password, string setting)
    {
        await using var database = await TestDatabase.CreateAsync();
        using var logs = new RecordedLogs();
        await using var app = new WalletApp(database.ConnectionString, logs) { AdminNameSetting = name, AdminPasswordSetting = password };

        var error = Assert.ThrowsAny<Exception>(app.CreateClient).ToString();

        Assert.Contains($"'{setting}'", error);
        Assert.Equal(["0"], await database.QueryAsync("SELECT COUNT(*) FROM [identity].AspNetUsers"));
        if (!string.IsNullOrEmpty(password))
        {
            Assert.DoesNotContain([error, .. logs.Lines], text => text.Contains(password));
        }
    }
}
