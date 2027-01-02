import Link from "next/link";

export function BackToWallet() {
  return (
    <Link href="/customer" className="link justify-self-start">
      Back to your wallet
    </Link>
  );
}
