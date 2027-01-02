import { ApiError, get, isResultUnknown, post, TRANSFER_UNKNOWN } from "./api";

/** In minor units. Held money is still in the balance, but it can't be spent (BR-05). */
export type Wallet = { balanceMinor: number; heldMinor: number; availableMinor: number };

export type FailureReason = "DeclinedByBank" | "BankUnreachable" | "TechnicalError";

/** One operation as the customer sees it. What doesn't apply is null. */
export type Transaction = {
  transactionId: string;
  type: "TopUp" | "Withdrawal" | "Transfer";
  amountMinor: number;
  status: "Pending" | "Completed" | "Failed";
  failureReason: FailureReason | null;
  direction: "Sent" | "Received" | null;
  otherPhoneNumber: string | null;
  createdAt: string;
};

/** Newest first. "next" is null on the last page (TDR-018). */
export type TransactionPage = { transactions: Transaction[]; next: string | null };

export const WALLET = "/api/wallet";
export const TRANSACTIONS = "/api/transactions";

export const transactionAddress = (id: string) => `${TRANSACTIONS}/${encodeURIComponent(id)}`;

export const getTransaction = (id: string) => get<Transaction>(transactionAddress(id));

export const getTransactionsAfter = (next: string) =>
  get<TransactionPage>(`${TRANSACTIONS}?after=${encodeURIComponent(next)}`);

type Transfer = { phoneNumber: string; amountMinor: number };

/**
 * Sends money, and returns the ID of the transfer. With a key that was already used, it is the first transfer (TDR-006).
 * Null if nothing was sent, because the login isn't the one that the page shows any more.
 */
export async function sendMoney(key: string, transfer: Transfer, checkLogin: () => Promise<boolean>): Promise<string | null> {
  try {
    // Inside the try: without an answer here, an earlier press of Send may still have sent the money.
    if (!(await checkLogin())) {
      return null;
    }
    return (await post<{ transactionId: string }>("/api/transfers", transfer, { "Idempotency-Key": key })).transactionId;
  } catch (error) {
    if (error instanceof ApiError && error.transactionId) {
      return error.transactionId;
    }
    throw isResultUnknown(error) ? new ApiError(TRANSFER_UNKNOWN) : error;
  }
}
