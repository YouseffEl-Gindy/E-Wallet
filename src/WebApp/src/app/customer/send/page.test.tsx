import { cleanup, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, test } from "vitest";
import { fakeApi, loggedInAs, problem, type Answer } from "@/testing/fakeApi";
import { router } from "@/testing/router";
import { transaction, wallet } from "@/testing/transactions";
import CustomerLayout from "../layout";
import TransactionPage from "../transactions/[id]/page";
import SendPage from "./page";

const ID = transaction().transactionId;
const GUID = /^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/;
const sent: Answer = { status: 200, body: { transactionId: ID, status: "Completed" } };
const sentBefore = problem(409, "idempotency_key_used", { transactionId: ID, transactionStatus: "Completed" });

const me = loggedInAs("01000000001", "Customer");
const lost: Answer = { status: 504, body: "An error page of the host" };
const unknown =
  "The wallet didn't answer, so we don't know if the money was sent. Press Send again on this page: it is never sent twice.";

/** The wallet, with the customer logged in. Returns only the transfers that it is asked for. */
function walletApi(answers: Parameters<typeof fakeApi>[0]) {
  const calls = fakeApi({ "GET /api/me": me, ...answers });
  return () => calls.filter((call) => call.request === "POST /api/transfers");
}

const button = () => screen.getByRole<HTMLButtonElement>("button", { name: "Send" });

async function fillIn(phoneNumber = "01112345678", amount = "50") {
  render(
    <CustomerLayout>
      <SendPage />
    </CustomerLayout>,
  );
  await userEvent.type(await screen.findByLabelText("Recipient's phone number"), phoneNumber);
  await userEvent.type(screen.getByLabelText("Amount in EGP"), amount);
}

test("T010-AC-01: after a transfer, the page shows Completed and the new balance", async () => {
  const transfers = walletApi({
    "POST /api/transfers": sent,
    [`GET /api/transactions/${ID}`]: { status: 200, body: transaction({ amountMinor: 10005 }) },
    "GET /api/wallet": wallet(39995),
  });
  await fillIn("01112345678", "100.05");

  await userEvent.click(button());

  await waitFor(() => expect(router.replace).toHaveBeenCalledWith(`/customer/transactions/${ID}`));
  expect(transfers()[0].body).toEqual({ phoneNumber: "01112345678", amountMinor: 10005 });
  expect(transfers()[0].idempotencyKey).toMatch(GUID);

  cleanup();
  render(await TransactionPage({ params: Promise.resolve({ id: ID }) }));

  expect(await screen.findByText("Completed")).toBeDefined();
  expect((await screen.findByText("Available")).nextElementSibling?.textContent).toBe("399.95 EGP");
});

test("T010-AC-03: a double click sends one request", async () => {
  const transfers = walletApi({ "POST /api/transfers": sent });
  await fillIn();

  await userEvent.dblClick(button());

  await waitFor(() => expect(router.replace).toHaveBeenCalled());
  expect(transfers()).toHaveLength(1);
  // The next page is opening, so the same transfer can't be sent from here again.
  expect(button().disabled).toBe(true);
});

test.each<[string, Answer]>([
  ["the connection broke", lost],
  ["the wallet doesn't know if it was saved", problem(500, "internal_server_error")],
])("T010-AC-03: when %s, Send uses the same key again, and the customer sees the first transfer", async (_, noAnswer) => {
  const transfers = walletApi({ "POST /api/transfers": [noAnswer, sentBefore] });
  await fillIn();
  await userEvent.click(button());
  expect((await screen.findByRole("alert")).textContent).toBe(unknown);
  expect(router.replace).not.toHaveBeenCalled();

  await userEvent.click(button());

  await waitFor(() => expect(router.replace).toHaveBeenCalledWith(`/customer/transactions/${ID}`));
  expect(transfers()).toHaveLength(2);
  expect(transfers()[0].idempotencyKey).toMatch(GUID);
  expect(transfers()[1].idempotencyKey).toBe(transfers()[0].idempotencyKey);
});

test("How 2: every new transfer gets a new key", async () => {
  const transfers = walletApi({ "POST /api/transfers": sent });
  await fillIn();
  await userEvent.click(button());
  await waitFor(() => expect(transfers()).toHaveLength(1));
  cleanup();

  await fillIn();
  await userEvent.click(button());

  await waitFor(() => expect(transfers()).toHaveLength(2));
  expect(transfers()[1].idempotencyKey).toMatch(GUID);
  expect(transfers()[1].idempotencyKey).not.toBe(transfers()[0].idempotencyKey);
});

const limits = "Enter an amount from 1.00 to 50,000.00 EGP.";

test.each<[string, string, Answer, string]>([
  ["not enough balance", "Amount in EGP", problem(422, "insufficient_funds"), "This is more than the available balance."],
  [
    "an unknown recipient",
    "Recipient's phone number",
    problem(404, "wallet_not_found"),
    "There is no wallet with this phone number. Check the number.",
  ],
  [
    "the customer's own number",
    "Recipient's phone number",
    problem(422, "transfer_to_self"),
    "This is your own number. Enter the number of someone else.",
  ],
  ["an amount outside the limits", "Amount in EGP", problem(400, "invalid_input", { errors: { amountMinor: [limits] } }), limits],
])("T010-AC-04: %s shows its own message at its field, and keeps what was typed", async (_, label, answer, message) => {
  walletApi({ "POST /api/transfers": answer });
  await fillIn("01112345678", "0.99");

  await userEvent.click(button());

  const error = await screen.findByText(message);
  const field = screen.getByLabelText<HTMLInputElement>(label);
  expect(field.getAttribute("aria-describedby")).toBe(error.id);
  expect(document.activeElement).toBe(field);
  expect(screen.getByLabelText<HTMLInputElement>("Amount in EGP").value).toBe("0.99");
  expect(button().disabled).toBe(false);
  expect(router.replace).not.toHaveBeenCalled();
});

test.each(["1,000", "1.005", "abc", " "])("T010-AC-04: the amount %j is refused before anything is sent", async (typed) => {
  const transfers = walletApi({});
  await fillIn("01112345678", typed);

  await userEvent.click(button());

  expect(await screen.findByText("Write the amount in digits, without commas. For example 100 or 100.05.")).toBeDefined();
  expect(transfers()).toHaveLength(0);
});

test("TDR-013: when someone else logged in, Send doesn't take the money from their wallet, also when the page didn't notice it", async () => {
  const transfers = walletApi({ "GET /api/me": [me, loggedInAs("01200000002", "Customer")], "POST /api/transfers": sent });
  await fillIn();

  await userEvent.click(button());

  expect(await screen.findByText("01200000002")).toBeDefined();
  expect(screen.getByLabelText<HTMLInputElement>("Amount in EGP").value).toBe("");
  expect(transfers()).toHaveLength(0);
  expect(router.replace).not.toHaveBeenCalled();
});

test("T010-AC-03: when the wallet can't be reached before the second Send, the page still doesn't say that nothing was sent", async () => {
  const transfers = walletApi({ "GET /api/me": [me, me, lost], "POST /api/transfers": lost });
  await fillIn();
  await userEvent.click(button());
  await screen.findByText(unknown);

  await userEvent.click(button());

  await waitFor(() => expect(button().disabled).toBe(false));
  expect(screen.getByRole("alert").textContent).toBe(unknown);
  expect(transfers()).toHaveLength(1);
});
