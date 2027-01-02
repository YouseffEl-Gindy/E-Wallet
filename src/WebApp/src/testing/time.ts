import { act } from "@testing-library/react";
import { vi } from "vitest";

/** Stops the clock that the page waits with. Call it before the page opens; the setup file starts it again. */
export const stopTime = () => vi.useFakeTimers({ toFake: ["setTimeout", "clearTimeout"] });

/** Lets the time pass, and everything that the page does in it. With 0, only what is already on its way. */
export const pass = (seconds: number) => act(() => vi.advanceTimersByTimeAsync(seconds * 1000));
