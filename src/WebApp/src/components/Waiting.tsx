import type { ComponentProps } from "react";
import { Loading } from "./Loading";

/** Fills the page until the wallet says who is logged in. */
export function Waiting(props: ComponentProps<typeof Loading>) {
  return (
    <main className="grid min-h-dvh place-content-center px-6">
      <Loading {...props} className="justify-items-center text-center" />
    </main>
  );
}
