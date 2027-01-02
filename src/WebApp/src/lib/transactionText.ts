import { formatAmount } from "./money";
import type { FailureReason, Transaction } from "./wallet";

const reasons: Record<FailureReason, string> = {
  DeclinedByBank: "The bank declined this operation.",
  // Top-ups and withdrawals are only made at a branch.
  BankUnreachable: "The bank couldn't be reached. Try again at the branch.",
  TechnicalError: "A technical error on our side stopped this operation.",
};

const time = new Intl.DateTimeFormat("en-GB", { dateStyle: "medium", timeStyle: "short" });

const isMoneyIn = ({ type, direction }: Transaction) => type === "TopUp" || direction === "Received";

export function titleOf({ type, direction, otherPhoneNumber }: Transaction): string {
  switch (type) {
    case "TopUp":
      return "Top-up";
    case "Withdrawal":
      return "Withdrawal";
    case "Transfer":
      return direction === "Received" ? `Received from ${otherPhoneNumber}` : `Sent to ${otherPhoneNumber}`;
  }
}

/** With + for money in and − for money out. A Failed operation moved nothing, so it has no sign. */
export function signedAmountOf(transaction: Transaction): string {
  const sign = transaction.status === "Failed" ? "" : isMoneyIn(transaction) ? "+" : "−";
  return sign + formatAmount(transaction.amountMinor);
}

/** Why it Failed. Null for any other transaction. */
export const failureOf = ({ failureReason }: Transaction) => failureReason && reasons[failureReason];

export const timeOf = ({ createdAt }: Transaction) => time.format(new Date(createdAt));
