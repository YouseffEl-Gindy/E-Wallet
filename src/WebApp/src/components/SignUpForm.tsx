"use client";

import { useRouter } from "next/navigation";
import { post } from "@/lib/api";
import { ApiForm, type Field } from "./ApiForm";

const fields: Field[] = [
  { name: "phoneNumber", label: "Phone number", type: "tel", autoComplete: "tel" },
  { name: "nationalId", label: "National ID number", type: "text", autoComplete: "off", inputMode: "numeric" },
  { name: "password", label: "Password", type: "password", autoComplete: "new-password" },
];

export function SignUpForm() {
  const router = useRouter();
  return (
    <ApiForm
      fields={fields}
      submitLabel="Open wallet"
      onSubmit={async (values) => {
        await post("/api/customers", values);
        // A sign-up doesn't log the customer in (PRD-007 AU-11).
        router.push("/login?account=ready");
      }}
    />
  );
}
