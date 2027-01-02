namespace EWallet.Wallets.Contracts;

/// <summary>Customer wallets: one per phone number (BR-15), each with its own ledger account.</summary>
public interface IWallets
{
    /// <summary>
    /// Creates a wallet with a balance of 0, together with its ledger account. It must run inside a unit of work, with
    /// whatever else the operation saves.
    /// </summary>
    /// <param name="phoneNumber">In its standard form, 01XXXXXXXXX.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    /// <exception cref="InvalidOperationException">No unit of work is running.</exception>
    Task CreateAsync(string phoneNumber, CancellationToken cancellationToken = default);

    /// <summary>The wallet on this phone number, or null if there is none.</summary>
    /// <param name="phoneNumber">In its standard form, 01XXXXXXXXX.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    Task<WalletInfo?> FindAsync(string phoneNumber, CancellationToken cancellationToken = default);

    /// <summary>The wallet with this ID.</summary>
    /// <exception cref="InvalidOperationException">There is no such wallet.</exception>
    Task<WalletInfo> GetAsync(long walletId, CancellationToken cancellationToken = default);

    /// <summary>The phone number of each of these wallets, by the wallet's ID. A wallet that doesn't exist is left out.</summary>
    Task<IReadOnlyDictionary<long, string>> FindPhoneNumbersAsync(
        IReadOnlyCollection<long> walletIds, CancellationToken cancellationToken = default);
}
