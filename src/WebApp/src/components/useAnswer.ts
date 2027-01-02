"use client";

import { useRouter } from "next/navigation";
import { useCallback, useEffect, useState } from "react";
import { get, isLoggedOut, messageOf } from "@/lib/api";

/**
 * What the wallet answers at an address. Undefined until it answers, and again while it is reloaded, so nothing old is
 * shown. Someone without a login is sent to the login page.
 * @param address Null while it is too early to ask.
 */
export function useAnswer<T>(address: string | null, loginPage: string) {
  const router = useRouter();
  const [data, setData] = useState<T>();
  const [error, setError] = useState<string>();
  const [attempt, setAttempt] = useState(1);

  useEffect(() => {
    if (address === null) {
      return;
    }

    let isOpen = true;
    get<T>(address).then(
      (found) => {
        if (isOpen) {
          setData(found);
          setError(undefined);
        }
      },
      (reason: unknown) => {
        if (!isOpen) {
          return;
        }
        if (isLoggedOut(reason)) {
          router.replace(loginPage);
        } else {
          setData(undefined);
          setError(messageOf(reason));
        }
      },
    );
    return () => {
      isOpen = false;
    };
  }, [address, attempt, loginPage, router]);

  const reload = useCallback(() => {
    setData(undefined);
    setError(undefined);
    setAttempt((before) => before + 1);
  }, []);

  return { data, error, isAnswered: data !== undefined || error !== undefined, reload };
}

export type Answer<T> = ReturnType<typeof useAnswer<T>>;
