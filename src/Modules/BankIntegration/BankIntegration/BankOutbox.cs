using EWallet.BankIntegration.Contracts;

namespace EWallet.BankIntegration;

internal sealed class BankOutbox(BankIntegrationDbContext database, TimeProvider time) : IBankOutbox
{
    public async Task AddAsync(BankRequestType type, Guid transactionId, long amountMinor, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A request for the bank is saved only inside a unit of work, together with its transaction.");
        }

        var now = time.GetUtcNow();
        database.OutboxMessages.Add(new OutboxMessage
        {
            TransactionId = transactionId,
            Type = type,
            AmountMinor = amountMinor,
            CreatedAt = now,
            NextAttemptAt = now,
        });
        await database.SaveChangesAsync(cancellationToken);
    }
}
