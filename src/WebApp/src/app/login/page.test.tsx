import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, test } from "vitest";
import { type Answer, fakeApi, loggedInAs, problem } from "@/testing/fakeApi";
import { router } from "@/testing/router";
import LoginPage from "./page";

const open = async (searchParams: { account?: string } = {}) =>
  render(await LoginPage({ searchParams: Promise.resolve(searchParams) }));

async function logIn() {
  await open();
  await userEvent.type(screen.getByLabelText("Phone number"), "01012345678");
  await userEvent.type(screen.getByLabelText("Password"), "abcdefgh");
  await userEvent.click(screen.getByRole("button", { name: "Log in" }));
}

test("T009-AC-02: after a sign-up the page says that the account is ready", async () => {
  await open({ account: "ready" });

  expect(screen.getByText("Your account is ready. Log in to open your wallet.").role).toBe("status");
});

test("T009-AC-02: without a sign-up the page says nothing about an account", async () => {
  await open();

  expect(screen.queryByText(/account is ready/)).toBeNull();
});

test.each([
  ["wrong_credentials", "These login details are wrong. Check them and try again."],
  ["account_locked", "Too many wrong passwords. Try again later."],
])("T009-AC-03: %s shows an error and stays on the page", async (code, message) => {
  fakeApi({ "POST /api/login": problem(401, code) });

  await logIn();

  expect((await screen.findByRole("alert")).textContent).toBe(message);
  expect(router.replace).not.toHaveBeenCalled();
  expect(screen.getByRole<HTMLButtonElement>("button", { name: "Log in" }).disabled).toBe(false);
});

test("T009-AC-04: a customer lands in the customer area", async () => {
  const calls = fakeApi({ "POST /api/login": { status: 204 }, "GET /api/me": loggedInAs("01012345678", "Customer") });

  await logIn();

  await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/customer"));
  expect(calls[0]).toEqual({ request: "POST /api/login", body: { phoneNumber: "01012345678", password: "abcdefgh" } });
});

test("while the wallet wakes up, the page says what it waits for, until the answer is there", async () => {
  const connecting = "Connecting to the wallet. This can take up to a minute.";
  const answer = Promise.withResolvers<Answer>();
  fakeApi({ "POST /api/login": answer.promise });

  await logIn();
  expect((await screen.findByText(connecting)).role).toBe("status");

  answer.resolve(problem(401, "wrong_credentials"));
  await screen.findByRole("alert");
  expect(screen.queryByText(connecting)).toBeNull();
});

test("a double click sends the login once", async () => {
  const calls = fakeApi({ "POST /api/login": { status: 204 }, "GET /api/me": loggedInAs("01012345678", "Customer") });
  await open();

  await userEvent.dblClick(screen.getByRole("button", { name: "Log in" }));

  await waitFor(() => expect(router.replace).toHaveBeenCalled());
  expect(calls.filter((call) => call.request === "POST /api/login")).toHaveLength(1);
});
