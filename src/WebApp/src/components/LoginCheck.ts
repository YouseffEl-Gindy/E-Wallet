"use client";

import { createContext, useContext } from "react";

/**
 * Asks the wallet whether the user that the page shows is still the one who is logged in. If it is someone else, the
 * area starts again and the answer is false. All tabs of a browser share one login, so this can change at any time.
 */
type Check = () => Promise<boolean>;

export const LoginCheck = createContext<Check | null>(null);

/** For a form that moves money: check right before sending, because the wallet takes it from whoever is logged in. */
export function useLoginCheck(): Check {
  const check = useContext(LoginCheck);
  if (!check) {
    throw new Error("Only a page inside an Area knows who is logged in.");
  }
  return check;
}
