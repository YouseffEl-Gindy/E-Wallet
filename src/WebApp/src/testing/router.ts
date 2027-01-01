import { vi } from "vitest";

/** Stands in for Next.js's router, so a test can see where a page sends the user. */
export const router = { push: vi.fn(), replace: vi.fn() };
