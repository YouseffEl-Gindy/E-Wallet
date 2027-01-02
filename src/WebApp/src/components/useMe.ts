"use client";

import { useRouter } from "next/navigation";
import { useCallback, useEffect } from "react";
import { isLoggedOut } from "@/lib/api";
import { getMe, type Me } from "@/lib/session";
import { useAnswer } from "./useAnswer";

const isSame = (now: Me, shown?: Me) => now.userName === shown?.userName && now.role === shown.role;

/**
 * Who is logged in. Undefined until the wallet answers. Someone without a login is sent to the login page.
 *
 * All tabs of a browser share one login. So it asks again when the user comes back to this one: after a login of someone
 * else in another tab, this page would show one customer and send the money of the other.
 */
export function useMe(loginPage: string) {
  const router = useRouter();
  const { data: me, error, reload: tryAgain } = useAnswer<Me>("/api/me", loginPage);

  useEffect(() => {
    if (!me) {
      return;
    }

    let isOpen = true;
    const askAgain = () => {
      if (document.visibilityState === "hidden") {
        return;
      }
      getMe().then(
        (now) => {
          if (isOpen && !isSame(now, me)) {
            tryAgain();
          }
        },
        (reason: unknown) => {
          // Without an answer nothing is known to have changed, so the page stays.
          if (isOpen && isLoggedOut(reason)) {
            router.replace(loginPage);
          }
        },
      );
    };
    // One for another tab, the other for another window next to this one.
    document.addEventListener("visibilitychange", askAgain);
    window.addEventListener("focus", askAgain);
    return () => {
      isOpen = false;
      document.removeEventListener("visibilitychange", askAgain);
      window.removeEventListener("focus", askAgain);
    };
  }, [me, loginPage, router, tryAgain]);

  const checkLogin = useCallback(async () => {
    const isStillShown = isSame(await getMe(), me);
    if (!isStillShown) {
      tryAgain();
    }
    return isStillShown;
  }, [me, tryAgain]);

  return { me, error, tryAgain, checkLogin };
}
