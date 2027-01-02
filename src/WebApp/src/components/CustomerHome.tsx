"use client";

import Link from "next/link";
import { loginPageOf } from "@/lib/session";
import { TRANSACTIONS, WALLET, type TransactionPage, type Wallet } from "@/lib/wallet";
import { Balance } from "./Balance";
import { TransactionList } from "./TransactionList";
import { useAnswer } from "./useAnswer";

export function CustomerHome() {
  const transactions = useAnswer<TransactionPage>(TRANSACTIONS, loginPageOf.Customer);
  // Read last, so the balance is never older than the statuses next to it.
  const { data: wallet, error, reload } = useAnswer<Wallet>(transactions.isAnswered ? WALLET : null, loginPageOf.Customer);
  return (
    <div className="grid items-start gap-10 lg:grid-cols-[minmax(0,5fr)_minmax(0,7fr)]">
      <div className="grid gap-4">
        <h1 className="text-4xl font-bold">Your wallet</h1>
        <Balance wallet={wallet} error={error} onTryAgain={reload} />
        <Link
          href="/customer/send"
          className="rounded-md bg-brass px-6 py-3 text-center text-lg font-bold text-petrol-deep hover:brightness-95"
        >
          Send money
        </Link>
      </div>
      <section className="grid gap-4">
        <h2 className="text-2xl font-bold">Transactions</h2>
        <TransactionList answer={transactions} onBalanceOutdated={reload} />
      </section>
    </div>
  );
}
