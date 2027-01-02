namespace EWallet.Shared;

/// <summary>
/// The connection broke during the commit, so a <see cref="UnitOfWork"/> may have saved everything or nothing. It never runs
/// the work again by itself, because that could move the money twice (TDR-009 §8). Never tell the user that nothing
/// happened, and check what was saved before doing the operation again.
/// </summary>
public sealed class CommitResultUnknownException(Exception cause)
    : Exception("The commit failed, and it isn't known whether the changes were saved.", cause);
