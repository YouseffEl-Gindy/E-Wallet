"use client";

import { loginPageOf } from "@/lib/session";
import { failureOf, signedAmountOf, timeOf, titleOf } from "@/lib/transactionText";
import { transactionAddress, WALLET, type Transaction, type Wallet } from "@/lib/wallet";
import { Balance } from "./Balance";
import { ErrorMessage } from "./ErrorMessage";
import { Loading } from "./Loading";
import { TransactionStatus } from "./TransactionStatus";
import { useAnswer } from "./useAnswer";
import { UnreadableStatus } from "./UnreadableStatus";
import { useLiveTransaction } from "./useLiveTransaction";

/** One transaction, and the balance after it. */
export function TransactionDetails({ id }: { id: string }) {
  const transaction = useAnswer<Transaction>(transactionAddress(id), loginPageOf.Customer);
  // Read last, so the balance is never older than the status next to it.
  const wallet = useAnswer<Wallet>(transaction.isAnswered ? WALLET : null, loginPageOf.Customer);
  return (
    <>
      {transaction.data ? (
        <Details transaction={transaction.data} onBalanceOutdated={wallet.reload} />
      ) : (
        <Loading error={transaction.error} onTryAgain={transaction.reload} />
      )}
      <Balance wallet={wallet.data} error={wallet.error} onTryAgain={wallet.reload} />
    </>
  );
}

function Details({ transaction: first, onBalanceOutdated }: { transaction: Transaction; onBalanceOutdated: () => void }) {
  const { transaction, isUnreadable } = useLiveTransaction(first, onBalanceOutdated);
  const failure = failureOf(transaction);
  return (
    <div className="grid justify-items-start gap-3 tabular-nums">
      <h1 className="text-3xl font-bold">{titleOf(transaction)}</h1>
      <p className="text-2xl font-bold">{signedAmountOf(transaction)}</p>
      <p>{timeOf(transaction)}</p>
      <TransactionStatus status={transaction.status} />
      {transaction.status === "Pending" && <UnreadableStatus isUnreadable={isUnreadable} />}
      {failure && <ErrorMessage>{failure}</ErrorMessage>}
    </div>
  );
}
