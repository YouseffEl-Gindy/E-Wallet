"use client";

import { useRouter } from "next/navigation";
import { logIn, type LoginAddress } from "@/lib/session";
import { ApiForm, type Field } from "./ApiForm";

const password: Field = { name: "password", label: "Password", type: "password", autoComplete: "current-password" };

const logins = {
  customer: {
    address: "/api/login",
    fields: [{ name: "phoneNumber", label: "Phone number", type: "tel", autoComplete: "username" }, password],
  },
  staff: {
    address: "/api/staff/login",
    fields: [{ name: "userName", label: "Branch code or user name", type: "text", autoComplete: "username" }, password],
  },
} satisfies Record<string, { address: LoginAddress; fields: Field[] }>;

export function LoginForm({ who }: { who: "customer" | "staff" }) {
  const router = useRouter();
  const { address, fields } = logins[who];
  return (
    <ApiForm
      fields={fields}
      submitLabel="Log in"
      onSubmit={async (values) => router.replace(await logIn(address, values))}
    />
  );
}
