type Props = { isWaiting: boolean; className?: string };

/**
 * Says what the user waits for. After a pause the wallet needs up to a minute to wake up. The element is always there,
 * because a screen reader only reads a text that appears inside an element it already knows.
 */
export function Connecting({ isWaiting, className }: Props) {
  return (
    <p role="status" className={className}>
      {isWaiting && "Connecting to the wallet. This can take up to a minute."}
    </p>
  );
}
