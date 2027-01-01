import type { Metadata } from "next";
import type { ReactNode } from "react";
import { Area } from "@/components/Area";

export const metadata: Metadata = { title: "Administration" };

export default function AdminLayout({ children }: { children: ReactNode }) {
  return <Area role="Admin">{children}</Area>;
}
