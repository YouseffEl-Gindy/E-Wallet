import type { ReactNode } from "react";
import { Area } from "@/components/Area";

export default function CustomerLayout({ children }: { children: ReactNode }) {
  return <Area role="Customer">{children}</Area>;
}
