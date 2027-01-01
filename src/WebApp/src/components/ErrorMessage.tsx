import type { ReactNode } from "react";

export function ErrorMessage({ children }: { children: ReactNode }) {
  return (
    <p role="alert" className="rounded-md bg-alarm-soft px-4 py-3 font-semibold text-alarm">
      {children}
    </p>
  );
}
