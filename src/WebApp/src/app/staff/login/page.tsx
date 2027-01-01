import type { Metadata } from "next";
import Link from "next/link";
import { LoginForm } from "@/components/LoginForm";

export const metadata: Metadata = { title: "Staff login" };

/** For branches and the admin. Plain on purpose, so nobody takes it for the customers' login. */
export default function StaffLoginPage() {
  return (
    <main className="grid min-h-dvh content-center justify-items-center px-6 py-10">
      <div className="grid w-full max-w-md gap-7 border-t-8 border-petrol bg-white px-6 py-10 sm:px-10">
        <h1 className="text-4xl font-bold">Staff login</h1>
        <p>For branches and the admin of E-Wallet.</p>
        <LoginForm who="staff" />
        <p>
          Looking for your own wallet?{" "}
          <Link href="/login" className="link">
            Customer login
          </Link>
        </p>
      </div>
    </main>
  );
}
