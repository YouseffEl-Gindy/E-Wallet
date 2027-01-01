import { expect, test, vi } from "vitest";
import { fakeApi, problem } from "@/testing/fakeApi";
import { ApiError, get, messageOf, post } from "./api";

const errorOf = async (call: Promise<unknown>) => {
  const error = await call.then(() => undefined, (reason: unknown) => reason);
  expect(error).toBeInstanceOf(ApiError);
  return error as ApiError;
};

test("TDR-018: every change gets its own antiforgery token, because a login or logout makes the old one useless", async () => {
  const calls = fakeApi({ "POST /api/login": { status: 204 }, "POST /api/logout": { status: 204 } });

  await post("/api/login", { phoneNumber: "01012345678" });
  await post("/api/logout");

  expect(calls).toEqual([
    { request: "POST /api/login", body: { phoneNumber: "01012345678" } },
    { request: "POST /api/logout", body: undefined },
  ]);
});

test("TDR-018: an error keeps its code, and its message comes from the code and not from the API's text", async () => {
  fakeApi({ "GET /api/me": problem(401, "unauthorized", { title: "Text that can change" }) });

  const error = await errorOf(get("/api/me"));

  expect(error.code).toBe("unauthorized");
  expect(messageOf(error)).toBe("Your session has ended. Log in again.");
});

test("TDR-018: a code that the web app doesn't know gets a general message", async () => {
  fakeApi({ "GET /api/me": problem(500, "internal_server_error") });

  expect(messageOf(await errorOf(get("/api/me")))).toBe("Something went wrong. Try again.");
});

test("an answer that isn't from the wallet, such as an error page of the host, means that the wallet can't be reached", async () => {
  vi.stubGlobal("fetch", async () => new Response("<html>504</html>", { status: 504 }));

  expect(messageOf(await errorOf(get("/api/me")))).toBe("The wallet can't be reached. Try again in a minute.");
});

test("a broken connection means that the wallet can't be reached", async () => {
  vi.stubGlobal("fetch", async () => Promise.reject(new TypeError("Failed to fetch")));

  expect((await errorOf(post("/api/login", {}))).code).toBe("unreachable");
});
