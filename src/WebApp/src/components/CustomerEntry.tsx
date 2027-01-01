import type { ReactNode } from "react";

// The prefixes of PRD-007 AU-08.
const PREFIXES = ["010", "011", "012", "015"];

type Props = { title: string; children: ReactNode };

/** The frame of the sign-up and the customers' login. The phone number is the wallet, so the numbers are the picture. */
export function CustomerEntry({ title, children }: Props) {
  return (
    <div className="grid min-h-dvh lg:grid-cols-[minmax(0,5fr)_minmax(0,7fr)]">
      <aside className="flex flex-col justify-between gap-4 bg-petrol px-6 py-6 text-white lg:px-12 lg:py-12">
        <p className="text-lg font-bold">E-Wallet</p>
        <p
          aria-hidden
          className="flex justify-between text-3xl font-black tabular-nums text-brass sm:justify-start sm:gap-8 sm:text-5xl lg:flex-col lg:gap-0 lg:text-[clamp(7rem,19vh,12rem)] lg:leading-[0.95]"
        >
          {PREFIXES.map((prefix) => (
            <span key={prefix}>{prefix}</span>
          ))}
        </p>
        <p className="max-w-xs text-lg">Your phone number is your wallet. Any Egyptian mobile number works.</p>
      </aside>
      <main className="grid content-center px-6 py-10 lg:px-20">
        <div className="grid w-full max-w-md gap-7">
          <h1 className="text-4xl font-bold">{title}</h1>
          {children}
        </div>
      </main>
    </div>
  );
}
