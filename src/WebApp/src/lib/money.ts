const PIASTER_DIGITS = 2;

/** 10005 is shown as "100.05 EGP" (BR-02). It only moves digits, so no fraction is ever calculated (TDR-004). */
export function formatAmount(amountMinor: number): string {
  const digits = String(Math.abs(amountMinor)).padStart(PIASTER_DIGITS + 1, "0");
  const sign = amountMinor < 0 ? "-" : "";
  return `${sign}${digits.slice(0, -PIASTER_DIGITS)}.${digits.slice(-PIASTER_DIGITS)} EGP`;
}

/**
 * The amount that the user typed, in minor units: "100.05" becomes 10005. Null if it isn't a number with at most 2
 * decimals. A comma is refused, because it means thousands for some people and decimals for others.
 */
export function readAmount(typed: string): number | null {
  const match = /^([0-9]+)(?:\.([0-9]{1,2}))?$/.exec(typed.trim());
  if (!match) {
    return null;
  }

  const [, pounds, piasters = ""] = match;
  const amountMinor = Number(pounds + piasters.padEnd(PIASTER_DIGITS, "0"));
  return Number.isSafeInteger(amountMinor) ? amountMinor : null;
}
