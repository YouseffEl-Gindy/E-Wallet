"use client";

import { useRouter } from "next/navigation";
import { useEffect, useEffectEvent, useState } from "react";
import { isLoggedOut } from "@/lib/api";
import { loginPageOf } from "@/lib/session";
import { getTransaction, type Transaction } from "@/lib/wallet";

const SECONDS_BETWEEN_QUESTIONS = 3;

/**
 * Keeps a Pending transaction up to date: it asks for the status every 3 seconds, until it is Completed or Failed
 * (TDR-014).
 * "isUnreadable" says that the last question got no answer. It keeps asking all the same.
 * @param onBalanceOutdated The shown balance may be wrong now: the transaction finished, or the wallet stopped
 * answering or answers again.
 */
export function useLiveTransaction(first: Transaction, onBalanceOutdated: () => void) {
  const router = useRouter();
  const [transaction, setTransaction] = useState(first);
  const [isUnreadable, setIsUnreadable] = useState(false);
  const reportOutdatedBalance = useEffectEvent(onBalanceOutdated);
  const { transactionId, status } = transaction;

  useEffect(() => {
    if (status !== "Pending") {
      return;
    }

    let isOpen = true;
    let wasReached = true;
    let timer: ReturnType<typeof setTimeout>;
    const askLater = () => {
      timer = setTimeout(ask, SECONDS_BETWEEN_QUESTIONS * 1000);
    };
    const ask = async () => {
      const answer = await getTransaction(transactionId).catch((reason: unknown) => ({ reason }));
      if (!isOpen) {
        return;
      }

      const isReached = !("reason" in answer);
      if (!isReached && isLoggedOut(answer.reason)) {
        router.replace(loginPageOf.Customer);
        return;
      }

      setIsUnreadable(!isReached);
      if (isReached && answer.status !== "Pending") {
        setTransaction(answer);
        reportOutdatedBalance();
        return;
      }

      if (isReached !== wasReached) {
        reportOutdatedBalance();
      }
      wasReached = isReached;
      askLater();
    };

    askLater();
    return () => {
      isOpen = false;
      clearTimeout(timer);
    };
  }, [transactionId, status, router]);

  return { transaction, isUnreadable };
}
