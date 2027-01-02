import { render, screen } from "@testing-library/react";
import { expect, test } from "vitest";
import type { Transaction } from "@/lib/wallet";
import { fakeApi, problem, type Answer } from "@/testing/fakeApi";
import { router } from "@/testing/router";
import { pass, stopTime } from "@/testing/time";
import { topUp, transaction, wallet, withdrawal } from "@/testing/transactions";
import TransactionPage from "./page";

const ID = transaction().transactionId;
const ASK = `GET /api/transactions/${ID}`;
const unreachable: Answer = { status: 504, body: "An error page of the host" };
const ok = (body: Transaction): Answer => ({ status: 200, body });

const open = async (id = ID) => render(await TransactionPage({ params: Promise.resolve({ id }) }));
const shown = (label: string) => screen.getByText(label).nextElementSibling?.textContent;
const requests = (calls: { request: string }[], request: string) => calls.filter((call) => call.request === request).length;

test("How 3, T010-AC-06: the page shows the type, amount, status, time and the other person's phone number", async () => {
  fakeApi({ [ASK]: ok(transaction({ direction: "Received" })), "GET /api/wallet": wallet(5000) });

  await open();

  expect((await screen.findByRole("heading", { level: 1 })).textContent).toBe("Received from 01112345678");
  expect(screen.getByText("+50.00 EGP")).toBeDefined();
  expect(screen.getByText("Completed")).toBeDefined();
  expect(screen.getByText("1 Jan 2027, 14:05")).toBeDefined();
});

test.each([
  ["Completed", null, 7000],
  ["Failed", "DeclinedByBank", 10000],
] as const)("T010-AC-02: Pending changes to %s without a refresh, and the page then stops asking", async (status, failureReason, balance) => {
  stopTime();
  const pending = withdrawal({ status: "Pending", amountMinor: 3000 });
  const calls = fakeApi({
    [ASK]: [ok(pending), ok(pending), ok({ ...pending, status, failureReason })],
    "GET /api/wallet": [wallet(10000, 3000), wallet(balance)],
  });
  await open();
  await pass(0);
  expect(screen.getByText("Pending")).toBeDefined();
  expect(shown("Available")).toBe("70.00 EGP");

  await pass(2.9);
  expect(requests(calls, ASK)).toBe(1);
  await pass(0.1);
  expect(requests(calls, ASK)).toBe(2);
  expect(screen.getByText("Pending")).toBeDefined();
  await pass(3);

  expect(screen.getByText(status)).toBeDefined();
  expect(screen.queryByText("Pending")).toBeNull();
  expect(shown("Total")).toBe(balance === 7000 ? "70.00 EGP" : "100.00 EGP");
  expect(shown("Held")).toBe("0.00 EGP");
  await pass(60);
  expect(requests(calls, ASK)).toBe(3);
  expect(requests(calls, "GET /api/wallet")).toBe(2);
});

test("T010-AC-02: a page that was closed stops asking", async () => {
  stopTime();
  const calls = fakeApi({ [ASK]: ok(topUp({ status: "Pending" })), "GET /api/wallet": wallet(0) });
  const { unmount } = await open();
  await pass(0);
  await pass(3);
  expect(requests(calls, ASK)).toBe(2);

  unmount();
  await pass(60);

  expect(requests(calls, ASK)).toBe(2);
});

test.each([
  ["BankUnreachable", "The bank couldn't be reached. Try again at the branch."],
  ["DeclinedByBank", "The bank declined this operation."],
  ["TechnicalError", "A technical error on our side stopped this operation."],
] as const)("T010-AC-05: an operation that Failed with %s says why", async (failureReason, message) => {
  fakeApi({ [ASK]: ok(topUp({ status: "Failed", failureReason })), "GET /api/wallet": wallet(0) });

  await open();

  expect(await screen.findByText("Failed")).toBeDefined();
  expect(screen.getByText(message)).toBeDefined();
});

test("T010-AC-08: when the API can't be reached while an operation is Pending, the page says so, hides the balance, and keeps asking", async () => {
  stopTime();
  const pending = withdrawal({ status: "Pending", amountMinor: 3000 });
  fakeApi({
    [ASK]: [ok(pending), unreachable, unreachable, ok(pending), ok({ ...pending, status: "Completed" })],
    "GET /api/wallet": [wallet(10000, 3000), unreachable, wallet(10000, 3000), wallet(7000)],
  });
  await open();
  await pass(0);
  expect(shown("Total")).toBe("100.00 EGP");

  await pass(3);
  expect(screen.getByRole("alert").textContent).toBe("The wallet can't be reached. Try again in a minute.");
  expect(screen.queryByText("Total")).toBeNull();
  await pass(3);
  expect(screen.queryByText("Total")).toBeNull();

  await pass(3);
  expect(screen.queryByRole("alert")).toBeNull();
  expect(shown("Total")).toBe("100.00 EGP");
  await pass(3);
  expect(screen.getByText("Completed")).toBeDefined();
  expect(shown("Total")).toBe("70.00 EGP");
});

test("T010-AC-08: when the new balance can't be read, the old one isn't shown", async () => {
  stopTime();
  const pending = withdrawal({ status: "Pending", amountMinor: 3000 });
  fakeApi({
    [ASK]: [ok(pending), ok({ ...pending, status: "Completed" })],
    "GET /api/wallet": [wallet(10000, 3000), unreachable],
  });
  await open();
  await pass(0);

  await pass(3);

  expect(screen.getByText("Completed")).toBeDefined();
  expect(screen.queryByText("Total")).toBeNull();
  expect(screen.getByRole("alert").textContent).toBe("The wallet can't be reached. Try again in a minute.");
});

test("a transaction that doesn't exist, or belongs to someone else, says so", async () => {
  fakeApi({ [ASK]: problem(404, "not_found"), "GET /api/wallet": wallet(0) });

  await open();

  expect((await screen.findByRole("alert")).textContent).toBe("There is no such transaction.");
});

test.each([ID.slice(0, -1), "x", "../me", `${ID}?a=b`])("the address of %j can't be a transaction, so the wallet isn't asked", async (id) => {
  const calls = fakeApi({});

  await open(id);

  expect(screen.getByRole("alert").textContent).toBe("There is no such transaction.");
  expect(calls).toHaveLength(0);
});

test("a session that ends while the page asks leads to the login page", async () => {
  stopTime();
  const calls = fakeApi({
    [ASK]: [ok(topUp({ status: "Pending" })), problem(401, "unauthorized")],
    "GET /api/wallet": wallet(0),
  });
  await open();
  await pass(0);

  await pass(3);

  expect(router.replace).toHaveBeenCalledWith("/login");
  await pass(60);
  expect(requests(calls, ASK)).toBe(2);
});

test("T010-AC-08: when only the status can't be read, the page says so, until it works again", async () => {
  stopTime();
  const pending = ok(withdrawal({ status: "Pending" }));
  const error = problem(500, "internal_server_error");
  fakeApi({ [ASK]: [pending, error, error, pending], "GET /api/wallet": wallet(10000, 5000) });
  await open();
  await pass(0);
  const message = "The status can't be read right now. This page keeps trying.";
  expect(screen.queryByText(message)).toBeNull();

  await pass(3);
  expect(screen.getByText(message).role).toBe("status");
  await pass(3);
  expect(screen.getByText(message)).toBeDefined();

  await pass(3);
  expect(screen.queryByText(message)).toBeNull();
  expect(screen.getByText("Pending")).toBeDefined();
});

test("T010-AC-08: the balance is read after the transaction, so it is never older than the status", async () => {
  stopTime();
  const answer = Promise.withResolvers<Answer>();
  const calls = fakeApi({ [ASK]: answer.promise, "GET /api/wallet": wallet(5000) });
  await open();
  await pass(0);
  expect(requests(calls, "GET /api/wallet")).toBe(0);

  answer.resolve(ok(withdrawal()));
  await pass(0);

  expect(screen.getByText("Completed")).toBeDefined();
  expect(shown("Total")).toBe("50.00 EGP");
});
