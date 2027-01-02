"use client";

import { useRouter } from "next/navigation";
import { useState } from "react";
import { ApiError } from "@/lib/api";
import { readAmount } from "@/lib/money";
import { sendMoney } from "@/lib/wallet";
import { ApiForm, type Field } from "./ApiForm";
import { useLoginCheck } from "./LoginCheck";

const fields: Field[] = [
  { name: "phoneNumber", label: "Recipient's phone number", type: "tel", autoComplete: "off" },
  { name: "amountMinor", label: "Amount in EGP", type: "text", autoComplete: "off", inputMode: "decimal" },
];

export function SendForm() {
  const router = useRouter();
  const checkLogin = useLoginCheck();
  // One key for as long as the form is open, so a transfer whose answer got lost is never sent twice (TDR-014).
  const [key] = useState(() => crypto.randomUUID());
  return (
    <ApiForm
      fields={fields}
      submitLabel="Send"
      onSubmit={async ({ phoneNumber, amountMinor: typed }) => {
        const amountMinor = readAmount(typed);
        if (amountMinor === null) {
          throw new ApiError("invalid_input", {
            amountMinor: ["Write the amount in digits, without commas. For example 100 or 100.05."],
          });
        }
        const transactionId = await sendMoney(key, { phoneNumber, amountMinor }, checkLogin);
        if (transactionId) {
          // Replaces this page, so "back" leads to the wallet and not to the form of a transfer that is done.
          router.replace(`/customer/transactions/${transactionId}`);
        }
      }}
    />
  );
}
