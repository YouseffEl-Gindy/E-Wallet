import { expect, test } from "vitest";
import { formatAmount, readAmount } from "./money";

test.each([
  [10005, "100.05 EGP"],
  [0, "0.00 EGP"],
  [5, "0.05 EGP"],
  [99, "0.99 EGP"],
  [100, "1.00 EGP"],
  [5_000_000, "50000.00 EGP"],
  [-5, "-0.05 EGP"],
  [Number.MAX_SAFE_INTEGER, "90071992547409.91 EGP"],
])("T009-AC-06: %i is shown as %s", (amountMinor, shown) => {
  expect(formatAmount(amountMinor)).toBe(shown);
});

test.each([
  ["100.05", 10005],
  ["100", 10000],
  ["100.5", 10050],
  ["0.01", 1],
  ["1.10", 110],
  [" 100.05 ", 10005],
  ["90071992547409.91", Number.MAX_SAFE_INTEGER],
])("T009-AC-06: %j typed by the user becomes %i", (typed, amountMinor) => {
  expect(readAmount(typed)).toBe(amountMinor);
});

test.each(["1.005", "abc", "", " ", "1,000", "1,5", "-1", "+1", "1.", ".5", "1e3", "1 000", "0x10", "٣", "90071992547409.92"])(
  "T009-AC-06: %j typed by the user is refused",
  (typed) => {
    expect(readAmount(typed)).toBeNull();
  },
);
