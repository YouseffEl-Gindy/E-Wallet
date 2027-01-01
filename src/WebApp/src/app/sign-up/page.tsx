import type { Metadata } from "next";
import Link from "next/link";
import { CustomerEntry } from "@/components/CustomerEntry";
import { SignUpForm } from "@/components/SignUpForm";

export const metadata: Metadata = { title: "Open a wallet" };

export default function SignUpPage() {
  return (
    <CustomerEntry title="Open your wallet">
      <p>This is a demo. Use a made-up national ID number, not your own.</p>
      <SignUpForm />
      <p>
        Already have a wallet?{" "}
        <Link href="/login" className="link">
          Log in
        </Link>
      </p>
    </CustomerEntry>
  );
}
