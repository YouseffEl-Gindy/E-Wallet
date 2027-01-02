import type { Metadata } from "next";
import { BackToWallet } from "@/components/BackToWallet";
import { ErrorMessage } from "@/components/ErrorMessage";
import { TransactionDetails } from "@/components/TransactionDetails";
import { ApiError, messageOf } from "@/lib/api";

export const metadata: Metadata = { title: "Transaction" };

// Of every transaction. A part of one, for example from a link that was cut off, can't be found.
const ID = /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i;

type Props = { params: Promise<{ id: string }> };

export default async function TransactionPage({ params }: Props) {
  const { id } = await params;
  return (
    <div className="grid max-w-md gap-7">
      <BackToWallet />
      {ID.test(id) ? <TransactionDetails id={id} /> : <ErrorMessage>{messageOf(new ApiError("not_found"))}</ErrorMessage>}
    </div>
  );
}
