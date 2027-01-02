import { Connecting } from "./Connecting";
import { ErrorMessage } from "./ErrorMessage";

type Props = { error?: string; onTryAgain: () => void; className?: string };

/** Stands where an answer of the wallet will be: it is still on its way, or it failed and can be asked for again. */
export function Loading({ error, onTryAgain, className = "justify-items-start" }: Props) {
  return (
    <div className={`grid gap-4 ${className}`}>
      <Connecting isWaiting={!error} />
      {error && (
        <>
          <ErrorMessage>{error}</ErrorMessage>
          <button type="button" onClick={onTryAgain} className="link">
            Try again
          </button>
        </>
      )}
    </div>
  );
}
