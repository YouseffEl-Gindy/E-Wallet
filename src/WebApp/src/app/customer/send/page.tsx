import type { Metadata } from "next";
import { BackToWallet } from "@/components/BackToWallet";
import { SendForm } from "@/components/SendForm";

export const metadata: Metadata = { title: "Send money" };

export default function SendPage() {
  return (
    <div className="grid max-w-md gap-7">
      <BackToWallet />
      <h1 className="text-4xl font-bold">Send money</h1>
      <SendForm />
    </div>
  );
}
