import type { Transaction } from "@/lib/wallet";

const looks: Record<Transaction["status"], string> = {
  Pending: "bg-brass text-petrol-deep",
  Completed: "bg-petrol/10 text-petrol",
  Failed: "bg-alarm-soft text-alarm",
};

/** Always in the page, so a screen reader reads the new status when it changes. */
export function TransactionStatus({ status }: { status: Transaction["status"] }) {
  return (
    <span role="status" className={`rounded px-2 py-0.5 text-sm font-semibold ${looks[status]}`}>
      {status}
    </span>
  );
}
