type Props = { isUnreadable: boolean; className?: string };

/** Says that a Pending status may be old. The element is always there, like the one of Connecting, for screen readers. */
export function UnreadableStatus({ isUnreadable, className = "" }: Props) {
  return (
    <p role="status" className={`text-sm font-semibold ${className}`}>
      {isUnreadable && "The status can't be read right now. This page keeps trying."}
    </p>
  );
}
