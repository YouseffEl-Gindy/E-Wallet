"use client";

import { useRouter } from "next/navigation";
import { useEffect, useState, type ReactNode } from "react";
import { areaOf, loginPageOf, logOut, type Role } from "@/lib/session";
import { Connecting } from "./Connecting";
import { ErrorMessage } from "./ErrorMessage";
import { LoginCheck } from "./LoginCheck";
import { useMe } from "./useMe";
import { Waiting } from "./Waiting";

type Props = { role: Role; children: ReactNode };

/**
 * The pages of one role. Anyone else is sent away. This only keeps people out of the wrong place: what protects the
 * data is the API, which checks the role of every request (TDR-014).
 */
export function Area({ role, children }: Props) {
  const router = useRouter();
  const { me, error, tryAgain, checkLogin } = useMe(loginPageOf[role]);
  const [isLeaving, setIsLeaving] = useState(false);
  const [logOutFailed, setLogOutFailed] = useState(false);

  useEffect(() => {
    if (me && me.role !== role) {
      router.replace(areaOf[me.role]);
    }
  }, [me, role, router]);

  if (me?.role !== role) {
    return <Waiting error={error} onTryAgain={tryAgain} />;
  }

  const leave = async () => {
    setIsLeaving(true);
    setLogOutFailed(false);
    try {
      await logOut();
      router.replace(loginPageOf[role]);
    } catch {
      setLogOutFailed(true);
      setIsLeaving(false);
    }
  };

  return (
    <>
      <header className="bg-petrol text-white">
        <div className="mx-auto flex max-w-5xl flex-wrap items-center gap-x-6 gap-y-1 px-6 py-4">
          <span className="text-lg font-bold">E-Wallet</span>
          <span className="ml-auto tabular-nums">{me.userName}</span>
          <button type="button" onClick={leave} disabled={isLeaving} className="link text-brass disabled:opacity-60">
            Log out
          </button>
        </div>
      </header>
      <main className="mx-auto max-w-5xl px-6 py-10">
        <Connecting isWaiting={isLeaving} className="mb-6 empty:mb-0" />
        {logOutFailed && <ErrorMessage>You are still logged in. Try again.</ErrorMessage>}
        <LoginCheck value={checkLogin}>{children}</LoginCheck>
      </main>
    </>
  );
}
