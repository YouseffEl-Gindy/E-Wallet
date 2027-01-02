import react from "@vitejs/plugin-react";
import { defineConfig } from "vitest/config";

export default defineConfig({
  plugins: [react()],
  resolve: { tsconfigPaths: true },
  test: {
    environment: "jsdom",
    // The pages show times in the time zone of the computer. In the tests it is always the same one.
    env: { TZ: "Africa/Cairo" },
    setupFiles: ["./vitest.setup.ts"],
  },
});
