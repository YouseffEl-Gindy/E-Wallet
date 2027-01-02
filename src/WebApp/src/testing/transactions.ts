import type { Transaction } from "@/lib/wallet";

const ID = "5f0c2a52-0000-4000-8000-000000000001";

/** A completed transfer that the customer sent, unless the test says something else. */
export const transaction = (different: Partial<Transaction> = {}): Transaction => ({
  transactionId: ID,
  type: "Transfer",
  amountMinor: 5000,
  status: "Completed",
  failureReason: null,
  direction: "Sent",
  otherPhoneNumber: "01112345678",
  createdAt: "2027-01-01T12:05:00+00:00",
  ...different,
});

export const withdrawal = (different: Partial<Transaction> = {}): Transaction =>
  transaction({ type: "Withdrawal", direction: null, otherPhoneNumber: null, ...different });

export const topUp = (different: Partial<Transaction> = {}): Transaction => withdrawal({ type: "TopUp", ...different });

export const wallet = (balanceMinor: number, heldMinor = 0) => ({
  status: 200,
  body: { balanceMinor, heldMinor, availableMinor: balanceMinor - heldMinor },
});
