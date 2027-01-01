import type { Metadata } from "next";
import type { ReactNode } from "react";
import { Area } from "@/components/Area";

export const metadata: Metadata = { title: "Your wallet" };

export default function CustomerLayout({ children }: { children: ReactNode }) {
  return <Area role="Customer">{children}</Area>;
}
