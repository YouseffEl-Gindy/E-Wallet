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
}
