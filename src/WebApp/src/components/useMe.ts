"use client";

import { useRouter } from "next/navigation";
import { useEffect, useState } from "react";
import { isLoggedOut, messageOf } from "@/lib/api";
import { getMe, type Me } from "@/lib/session";

/** Who is logged in. Undefined until the wallet answers. Someone without a login is sent to the login page. */
export function useMe(loginPage: string) {
  const router = useRouter();
  const [me, setMe] = useState<Me>();
  const [error, setError] = useState<string>();
  const [attempt, setAttempt] = useState(1);

  useEffect(() => {
    let isOpen = true;
    getMe().then(
      (found) => {
        if (isOpen) {
          setMe(found);
        }
      },
      (reason: unknown) => {
        if (!isOpen) {
          return;
        }
        if (isLoggedOut(reason)) {
          router.replace(loginPage);
        } else {
          setError(messageOf(reason));
        }
      },
    );
    return () => {
      isOpen = false;
    };
  }, [attempt, loginPage, router]);

  const tryAgain = () => {
    setError(undefined);
    setAttempt(attempt + 1);
  };

  return { me, error, tryAgain };
}
