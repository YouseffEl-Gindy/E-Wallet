import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, test } from "vitest";
import type { Transaction } from "@/lib/wallet";
import { fakeApi, problem, type Answer } from "@/testing/fakeApi";
import { router } from "@/testing/router";
import { pass, stopTime } from "@/testing/time";
import { topUp, transaction, wallet, withdrawal } from "@/testing/transactions";
import CustomerPage from "./page";

const unreachable: Answer = { status: 504, body: "An error page of the host" };
const list = (transactions: Transaction[], next: string | null = null): Answer => ({ status: 200, body: { transactions, next } });
const many = (count: number, firstAmount: number) =>
  Array.from({ length: count }, (_, index) => transaction({ transactionId: `id-${firstAmount + index}`, amountMinor: firstAmount + index }));

/** The amount next to a label of the balance. */
const shown = (label: string) => screen.getByText(label).nextElementSibling?.textContent;
const requests = (calls: { request: string }[], request: string) => calls.filter((call) => call.request === request).length;

test("T010-AC-07: while a withdrawal is Pending, the page shows the held amount and the lower available balance", async () => {
  fakeApi({
    "GET /api/wallet": wallet(10000, 3000),
    "GET /api/transactions": list([withdrawal({ status: "Pending", amountMinor: 3000 })]),
  });

  render(<CustomerPage />);

  const row = await screen.findByRole("listitem");
  expect(row.textContent).toContain("Withdrawal");
  expect(row.textContent).toContain("Pending");
  await screen.findByText("Available");
  expect(shown("Available")).toBe("70.00 EGP");
  expect(shown("Held")).toBe("30.00 EGP");
  expect(shown("Total")).toBe("100.00 EGP");
});

test("T010-AC-06: a received transfer is money in, with the sender's phone number, and the others say which way the money went", async () => {
  fakeApi({
    "GET /api/wallet": wallet(0),
    "GET /api/transactions": list([
      transaction({ transactionId: "1", direction: "Received", otherPhoneNumber: "01298765432" }),
      transaction({ transactionId: "2" }),
      topUp({ transactionId: "3" }),
      withdrawal({ transactionId: "4" }),
      topUp({ transactionId: "5", status: "Failed", failureReason: "DeclinedByBank" }),
    ]),
  });

  render(<CustomerPage />);

  const rows = await screen.findAllByRole("listitem");
  const expected = [
    ["Received from 01298765432", "+50.00 EGP"],
    ["Sent to 01112345678", "−50.00 EGP"],
    ["Top-up", "+50.00 EGP"],
    ["Withdrawal", "−50.00 EGP"],
    // Nothing moved, so there is no sign.
    ["Top-up", "50.00 EGP"],
  ];
  expect(rows).toHaveLength(expected.length);
  expected.forEach(([title, amount], index) => {
    expect(within(rows[index]).getByText(title)).toBeDefined();
    expect(within(rows[index]).getByText(amount)).toBeDefined();
  });
  // 12:05 in UTC. The tests run in Cairo's time.
  expect(within(rows[0]).getByText("1 Jan 2027, 14:05")).toBeDefined();
  expect(within(rows[0]).getByRole("link").getAttribute("href")).toBe("/customer/transactions/1");
});

test("How 1: the next 20 are loaded after the last one, until there are no more", async () => {
  const calls = fakeApi({
    "GET /api/wallet": wallet(0),
    "GET /api/transactions": list(many(20, 101), "id-120"),
    "GET /api/transactions?after=id-120": list(many(5, 201)),
  });
  render(<CustomerPage />);
  expect(await screen.findAllByRole("listitem")).toHaveLength(20);

  await userEvent.click(screen.getByRole("button", { name: "Show more" }));

  await waitFor(() => expect(screen.getAllByRole("listitem")).toHaveLength(25));
  expect(screen.getAllByRole("listitem")[24].textContent).toContain("2.05 EGP");
  expect(screen.queryByRole("button", { name: "Show more" })).toBeNull();
  expect(requests(calls, "GET /api/transactions?after=id-120")).toBe(1);
});

test("when the next 20 can't be loaded, the page says so, keeps the list, and can try again", async () => {
  fakeApi({
    "GET /api/wallet": wallet(0),
    "GET /api/transactions": list(many(20, 101), "id-120"),
    "GET /api/transactions?after=id-120": [unreachable, list(many(5, 201))],
  });
  render(<CustomerPage />);
  await userEvent.click(await screen.findByRole("button", { name: "Show more" }));
  expect((await screen.findByRole("alert")).textContent).toBe("The wallet can't be reached. Try again in a minute.");
  expect(screen.getAllByRole("listitem")).toHaveLength(20);

  await userEvent.click(screen.getByRole("button", { name: "Show more" }));

  await waitFor(() => expect(screen.getAllByRole("listitem")).toHaveLength(25));
  expect(screen.queryByRole("alert")).toBeNull();
});

test("a customer without transactions sees how money gets into the wallet", async () => {
  fakeApi({ "GET /api/wallet": wallet(0), "GET /api/transactions": list([]) });

  render(<CustomerPage />);

  expect(await screen.findByText("No transactions yet. Top up your wallet at any branch.")).toBeDefined();
  expect(screen.getByRole("link", { name: "Send money" }).getAttribute("href")).toBe("/customer/send");
});

test("T010-AC-02: every Pending operation of the list updates by itself, and the balance follows", async () => {
  stopTime();
  const first = withdrawal({ transactionId: "1", status: "Pending", amountMinor: 3000 });
  const second = topUp({ transactionId: "2", status: "Pending", amountMinor: 2000 });
  const calls = fakeApi({
    "GET /api/wallet": [wallet(10000, 3000), wallet(7000)],
    "GET /api/transactions": list([first, second, transaction({ transactionId: "3" })]),
    "GET /api/transactions/1": [{ status: 200, body: first }, { status: 200, body: { ...first, status: "Completed" } }],
    "GET /api/transactions/2": { status: 200, body: second },
  });
  render(<CustomerPage />);
  await pass(0);
  expect(screen.getAllByText("Pending")).toHaveLength(2);

  await pass(3);
  expect(shown("Total")).toBe("100.00 EGP");
  await pass(3);

  const rows = screen.getAllByRole("listitem");
  expect(rows[0].textContent).toContain("Completed");
  expect(rows[1].textContent).toContain("Pending");
  expect(shown("Total")).toBe("70.00 EGP");
  expect(shown("Held")).toBe("0.00 EGP");
  await pass(3);
  expect(requests(calls, "GET /api/transactions/1")).toBe(2);
  expect(requests(calls, "GET /api/transactions/2")).toBe(3);
  expect(requests(calls, "GET /api/transactions/3")).toBe(0);
});

test("T010-AC-08: when the API can't be reached, the page says so and shows no balance, until it works again", async () => {
  fakeApi({ "GET /api/wallet": [unreachable, wallet(10000)], "GET /api/transactions": list([]) });

  render(<CustomerPage />);

  expect((await screen.findByRole("alert")).textContent).toBe("The wallet can't be reached. Try again in a minute.");
  expect(screen.queryByText("Available")).toBeNull();
  expect(screen.queryByText(/\d EGP/)).toBeNull();

  await userEvent.click(screen.getByRole("button", { name: "Try again" }));

  await screen.findByText("Available");
  expect(shown("Available")).toBe("100.00 EGP");
  expect(screen.queryByRole("alert")).toBeNull();
});

test("T010-AC-08: when the list can't be loaded, the page doesn't say that there are no transactions", async () => {
  fakeApi({ "GET /api/wallet": wallet(10000), "GET /api/transactions": unreachable });

  render(<CustomerPage />);

  expect((await screen.findByRole("alert")).textContent).toBe("The wallet can't be reached. Try again in a minute.");
  expect(screen.queryByText(/No transactions yet/)).toBeNull();
});

test("a session that ended leads to the login page", async () => {
  fakeApi({ "GET /api/wallet": problem(401, "unauthorized"), "GET /api/transactions": problem(401, "unauthorized") });

  render(<CustomerPage />);

  await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/login"));
});

test("T010-AC-08: when only the status of an operation can't be read, its row says so", async () => {
  stopTime();
  fakeApi({
    "GET /api/wallet": wallet(10000, 5000),
    "GET /api/transactions": list([withdrawal({ transactionId: "1", status: "Pending" }), transaction({ transactionId: "2" })]),
    "GET /api/transactions/1": problem(500, "internal_server_error"),
  });
  render(<CustomerPage />);
  await pass(0);

  await pass(3);

  const rows = screen.getAllByRole("listitem");
  expect(rows[0].textContent).toContain("The status can't be read right now. This page keeps trying.");
  expect(rows[1].textContent).not.toContain("can't be read");
});

test("T010-AC-08: the balance is read after the list, so it is never older than the statuses", async () => {
  stopTime();
  const answer = Promise.withResolvers<Answer>();
  const calls = fakeApi({ "GET /api/wallet": wallet(5000), "GET /api/transactions": answer.promise });
  render(<CustomerPage />);
  await pass(0);
  expect(requests(calls, "GET /api/wallet")).toBe(0);

  answer.resolve(list([withdrawal()]));
  await pass(0);

  expect(shown("Total")).toBe("50.00 EGP");
});

test("T010-AC-08: when the list is loaded again and the balance can't be, the old balance isn't shown", async () => {
  stopTime();
  fakeApi({
    "GET /api/wallet": [wallet(10000, 5000), unreachable],
    "GET /api/transactions": [unreachable, list([withdrawal()])],
  });
  render(<CustomerPage />);
  await pass(0);
  expect(shown("Total")).toBe("100.00 EGP");

  fireEvent.click(screen.getByRole("button", { name: "Try again" }));
  await pass(0);

  expect(screen.getByText("Completed")).toBeDefined();
  expect(screen.queryByText("Total")).toBeNull();
  expect(screen.getByRole("alert").textContent).toBe("The wallet can't be reached. Try again in a minute.");
});
