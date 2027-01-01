import { Connecting } from "./Connecting";
import { ErrorMessage } from "./ErrorMessage";

type Props = { error?: string; onTryAgain: () => void };

/** Fills the page until the wallet says who is logged in. */
export function Waiting({ error, onTryAgain }: Props) {
  return (
    <main className="grid min-h-dvh place-content-center gap-4 px-6 text-center">
      <Connecting isWaiting={!error} />
      {error && (
        <>
          <ErrorMessage>{error}</ErrorMessage>
          <button type="button" onClick={onTryAgain} className="link justify-self-center">
            Try again
          </button>
        </>
      )}
    </main>
  );
}
