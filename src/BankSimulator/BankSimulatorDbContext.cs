using Microsoft.EntityFrameworkCore;

namespace EWallet.BankSimulator;

/// <summary>The bank's records. It has its own connection and never takes part in the wallet's transactions (TDR-012).</summary>
internal sealed class BankSimulatorDbContext(DbContextOptions<BankSimulatorDbContext> options) : DbContext(options)
{
    public const string Schema = "bank_simulator";

    public DbSet<BankRequest> Requests => Set<BankRequest>();

    public DbSet<SimulatorSettings> Settings => Set<SimulatorSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<BankRequest>(request =>
        {
            request.ToTable("Requests", table =>
            {
                table.HasCheckConstraint("CK_Requests_Type", $"[Type] IN ({(int)BankRequestType.Deposit}, {(int)BankRequestType.Withdrawal})");
                table.HasCheckConstraint("CK_Requests_AmountMinor", "[AmountMinor] > 0");
                // Every scenario except BankUnavailable, which records nothing.
                table.HasCheckConstraint("CK_Requests_Scenario", $"[Scenario] BETWEEN {(int)Scenario.Approve} AND {(int)Scenario.WebhookFails}");
                var answersLater = $"({(int)Scenario.PendingThenApproved}, {(int)Scenario.PendingThenFailed}, {(int)Scenario.WebhookFails})";
                table.HasCheckConstraint(
                    "CK_Requests_FinalAt",
                    $"([Scenario] IN {answersLater} AND [FinalAt] IS NOT NULL) OR ([Scenario] NOT IN {answersLater} AND [FinalAt] IS NULL)");
                table.HasCheckConstraint(
                    "CK_Requests_ChangedStatus",
                    $"[ChangedStatus] IN ({(int)BankStatus.Pending}, {(int)BankStatus.Approved}, {(int)BankStatus.Failed})");
                var withWebhook = string.Join(", ", ScenarioRules.WithWebhook.Select(scenario => (int)scenario));
                table.HasCheckConstraint(
                    "CK_Requests_WebhookTriedAt",
                    $"[WebhookTriedAt] IS NULL OR ([Scenario] IN ({withWebhook}) AND [WebhookTriedAt] > [FinalAt])");
                var results = $"({(int)WebhookResult.Delivered}, {(int)WebhookResult.ErrorAnswer}, {(int)WebhookResult.NoAnswer})";
                table.HasCheckConstraint(
                    "CK_Requests_WebhookResult", $"[WebhookResult] IS NULL OR ([WebhookTriedAt] IS NOT NULL AND [WebhookResult] IN {results})");
            });
            request.HasIndex(r => r.Reference).IsUnique();
        });

        modelBuilder.Entity<SimulatorSettings>(settings =>
        {
            settings.ToTable("Settings", table =>
            {
                table.HasCheckConstraint("CK_Settings_Id", $"[Id] = {SimulatorSettings.OnlyId}");
                table.HasCheckConstraint("CK_Settings_Scenario", $"[Scenario] BETWEEN {(int)Scenario.Approve} AND {(int)Scenario.BankUnavailable}");
                table.HasCheckConstraint(
                    "CK_Settings_WebhookDelaySeconds",
                    $"[WebhookDelaySeconds] BETWEEN {SimulatorSettings.MinDelaySeconds} AND {SimulatorSettings.MaxDelaySeconds}");
            });
            settings.Property(s => s.Id).ValueGeneratedNever();
            // The defaults, written once by the first migration. Changing them in the code later makes a migration that
            // overwrites what an admin has chosen.
            settings.HasData(new SimulatorSettings());
        });
    }
}
