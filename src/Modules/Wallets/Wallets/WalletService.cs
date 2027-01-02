using EWallet.Ledger.Contracts;
using EWallet.Wallets.Contracts;
using Microsoft.EntityFrameworkCore;

namespace EWallet.Wallets;

internal sealed class WalletService(WalletsDbContext database, ILedger ledger) : IWallets
{
    public async Task CreateAsync(string phoneNumber, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A wallet must be created inside a unit of work.");
        }

        var account = await ledger.CreateCustomerAccountAsync(cancellationToken);
        database.Wallets.Add(new Wallet { PhoneNumber = phoneNumber, LedgerAccountId = account });
        await database.SaveChangesAsync(cancellationToken);
    }

    public Task<WalletInfo?> FindAsync(string phoneNumber, CancellationToken cancellationToken) =>
        database.Wallets.Where(wallet => wallet.PhoneNumber == phoneNumber)
            .Select(wallet => new WalletInfo(wallet.Id, wallet.LedgerAccountId)).SingleOrDefaultAsync(cancellationToken);

    public async Task<WalletInfo> GetAsync(long walletId, CancellationToken cancellationToken) =>
        await database.Wallets.Where(wallet => wallet.Id == walletId)
            .Select(wallet => new WalletInfo(wallet.Id, wallet.LedgerAccountId)).SingleOrDefaultAsync(cancellationToken)
        ?? throw new InvalidOperationException($"There is no wallet {walletId}.");

    public async Task<IReadOnlyDictionary<long, string>> FindPhoneNumbersAsync(
        IReadOnlyCollection<long> walletIds, CancellationToken cancellationToken) =>
        await database.Wallets.Where(wallet => walletIds.Contains(wallet.Id))
            .Select(wallet => new { wallet.Id, wallet.PhoneNumber })
            .ToDictionaryAsync(wallet => wallet.Id, wallet => wallet.PhoneNumber, cancellationToken);
}
