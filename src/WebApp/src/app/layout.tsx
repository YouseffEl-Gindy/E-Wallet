import type { Metadata } from "next";
import localFont from "next/font/local";
import type { ReactNode } from "react";
import "./globals.css";

// The Latin letters of Google's font Cairo. The file is kept here, so a build doesn't need Google.
const cairo = localFont({ src: "../fonts/Cairo-latin.woff2", weight: "200 1000", variable: "--font-cairo" });

export const metadata: Metadata = {
  title: { default: "E-Wallet", template: "%s | E-Wallet" },
  description: "A demo wallet on your phone number. Don't use real money or real personal data.",
};

export default function RootLayout({ children }: { children: ReactNode }) {
  return (
    <html lang="en" className={cairo.variable}>
      <body>{children}</body>
    </html>
  );
}
