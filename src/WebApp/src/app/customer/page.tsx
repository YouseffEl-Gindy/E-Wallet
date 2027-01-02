import type { Metadata } from "next";
import { CustomerHome } from "@/components/CustomerHome";

// Here and not in the layout: a title there switches off the "| E-Wallet" of the root layout for the pages below it.
export const metadata: Metadata = { title: "Your wallet" };

export default function CustomerPage() {
  return <CustomerHome />;
}
