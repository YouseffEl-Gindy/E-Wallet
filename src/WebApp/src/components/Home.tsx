"use client";

import { useRouter } from "next/navigation";
import { useEffect } from "react";
import { areaOf, loginPageOf } from "@/lib/session";
import { useMe } from "./useMe";
import { Waiting } from "./Waiting";

/** Sends everyone to their own area, or to the customers' login page. */
export function Home() {
  const router = useRouter();
  const { me, error, tryAgain } = useMe(loginPageOf.Customer);

  useEffect(() => {
    if (me) {
      router.replace(areaOf[me.role]);
    }
  }, [me, router]);

  return <Waiting error={error} onTryAgain={tryAgain} />;
}
