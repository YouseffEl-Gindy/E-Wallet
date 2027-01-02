import Link from "next/link";
import { failureOf, signedAmountOf, timeOf, titleOf } from "@/lib/transactionText";
import type { Transaction } from "@/lib/wallet";
import { TransactionStatus } from "./TransactionStatus";
import { UnreadableStatus } from "./UnreadableStatus";
import { useLiveTransaction } from "./useLiveTransaction";

type Props = { transaction: Transaction; onBalanceOutdated: () => void };

export function TransactionRow({ transaction: first, onBalanceOutdated }: Props) {
  const { transaction, isUnreadable } = useLiveTransaction(first, onBalanceOutdated);
  const failure = failureOf(transaction);
  return (
    <li className="grid grid-cols-[1fr_auto] gap-x-4 gap-y-1 py-4 tabular-nums">
      <Link href={`/customer/transactions/${transaction.transactionId}`} className="link">
        {titleOf(transaction)}
      </Link>
      <span className="text-right font-bold">{signedAmountOf(transaction)}</span>
      <span className="text-sm">{timeOf(transaction)}</span>
      <span className="text-right">
        <TransactionStatus status={transaction.status} />
      </span>
      {transaction.status === "Pending" && <UnreadableStatus isUnreadable={isUnreadable} className="col-span-2" />}
      {failure && <p className="col-span-2 text-sm font-semibold text-alarm">{failure}</p>}
    </li>
  );
}
