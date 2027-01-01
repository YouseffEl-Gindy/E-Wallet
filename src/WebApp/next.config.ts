import type { NextConfig } from "next";

const walletAddress = process.env.WALLET_API_URL;
if (!walletAddress) {
  throw new Error("The setting WALLET_API_URL is missing. See README.md.");
}

// The browser only talks to the web app's own address, so the login cookie belongs to it (TDR-019).
const nextConfig: NextConfig = {
  poweredByHeader: false,
  async rewrites() {
    return [{ source: "/api/:path*", destination: `${walletAddress}/api/:path*` }];
  },
};

export default nextConfig;
