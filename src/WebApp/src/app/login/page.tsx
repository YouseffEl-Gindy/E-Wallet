import type { Metadata } from "next";
import Link from "next/link";
import { CustomerEntry } from "@/components/CustomerEntry";
import { LoginForm } from "@/components/LoginForm";

export const metadata: Metadata = { title: "Log in" };

type Props = { searchParams: Promise<{ account?: string | string[] }> };

export default async function LoginPage({ searchParams }: Props) {
  const isNewAccount = (await searchParams).account === "ready";
  return (
    <CustomerEntry title="Log in to your wallet">
      {isNewAccount && (
        <p role="status" className="rounded-md bg-brass px-4 py-3 font-semibold">
          Your account is ready. Log in to open your wallet.
        </p>
      )}
      <LoginForm who="customer" />
      <p>
        New here?{" "}
        <Link href="/sign-up" className="link">
          Open a wallet
        </Link>
      </p>
      <p>
        Working at a branch?{" "}
        <Link href="/staff/login" className="link">
          Staff login
        </Link>
      </p>
    </CustomerEntry>
  );
}
