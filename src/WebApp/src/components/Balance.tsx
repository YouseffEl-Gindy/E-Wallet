import { formatAmount } from "@/lib/money";
import type { Wallet } from "@/lib/wallet";
import { Loading } from "./Loading";

type Props = { wallet?: Wallet; error?: string; onTryAgain: () => void };

/** What the customer can spend, in the large numbers of the login page, and how it adds up. */
export function Balance({ wallet, error, onTryAgain }: Props) {
  return (
    <section aria-label="Balance" className="grid min-h-56 content-center rounded-lg bg-petrol px-6 py-8 text-white">
      {wallet ? (
        <dl className="grid grid-cols-2 gap-x-6 gap-y-5 tabular-nums">
          <div className="col-span-2">
            <dt>Available</dt>
            <dd className="text-4xl font-black text-brass sm:text-5xl">{formatAmount(wallet.availableMinor)}</dd>
          </div>
          <div>
            <dt>Held</dt>
            <dd className="text-lg font-semibold">{formatAmount(wallet.heldMinor)}</dd>
          </div>
          <div>
            <dt>Total</dt>
            <dd className="text-lg font-semibold">{formatAmount(wallet.balanceMinor)}</dd>
          </div>
        </dl>
      ) : (
        <Loading error={error} onTryAgain={onTryAgain} />
      )}
    </section>
  );
}
