"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { isLoggedOut, messageOf } from "@/lib/api";
import { loginPageOf } from "@/lib/session";
import { getTransactionsAfter, type TransactionPage } from "@/lib/wallet";
import { ErrorMessage } from "./ErrorMessage";
import { Loading } from "./Loading";
import { TransactionRow } from "./TransactionRow";
import type { Answer } from "./useAnswer";

type Props = {
  /** The first page. */
  answer: Answer<TransactionPage>;
  onBalanceOutdated: () => void;
};

/** The customer's operations, newest first, 20 at a time (PRD-007 WA-09). */
export function TransactionList({ answer, onBalanceOutdated }: Props) {
  const router = useRouter();
  const { data: first, error, reload } = answer;
  const [later, setLater] = useState<TransactionPage[]>([]);
  const [isLoadingMore, setIsLoadingMore] = useState(false);
  const [moreError, setMoreError] = useState<string>();

  if (!first) {
    return <Loading error={error} onTryAgain={reload} />;
  }

  const pages = [first, ...later];
  const transactions = pages.flatMap((page) => page.transactions);
  const next = pages[pages.length - 1].next;

  const showMore = async (after: string) => {
    setIsLoadingMore(true);
    setMoreError(undefined);
    try {
      const page = await getTransactionsAfter(after);
      setLater((before) => [...before, page]);
    } catch (reason) {
      if (isLoggedOut(reason)) {
        router.replace(loginPageOf.Customer);
      } else {
        setMoreError(messageOf(reason));
      }
    } finally {
      setIsLoadingMore(false);
    }
  };

  if (transactions.length === 0) {
    return <p>No transactions yet. Top up your wallet at any branch.</p>;
  }

  return (
    <div className="grid gap-4">
      <ul className="divide-y divide-petrol/15 rounded-lg bg-white px-5">
        {transactions.map((transaction) => (
          <TransactionRow key={transaction.transactionId} transaction={transaction} onBalanceOutdated={onBalanceOutdated} />
        ))}
      </ul>
      {moreError && <ErrorMessage>{moreError}</ErrorMessage>}
      {next && (
        <button type="button" onClick={() => showMore(next)} disabled={isLoadingMore} className="link justify-self-start disabled:opacity-60">
          Show more
        </button>
      )}
    </div>
  );
}
