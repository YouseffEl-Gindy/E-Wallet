import type { Metadata } from "next";
import type { ReactNode } from "react";
import { Area } from "@/components/Area";

export const metadata: Metadata = { title: "Branch" };

export default function BranchLayout({ children }: { children: ReactNode }) {
  return <Area role="Branch">{children}</Area>;
}
