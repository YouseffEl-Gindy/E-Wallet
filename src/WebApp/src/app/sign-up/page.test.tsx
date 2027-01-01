import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, test } from "vitest";
import { fakeApi, problem } from "@/testing/fakeApi";
import { router } from "@/testing/router";
import SignUpPage from "./page";

const phoneNumber = () => screen.getByLabelText<HTMLInputElement>("Phone number");
const nationalId = () => screen.getByLabelText<HTMLInputElement>("National ID number");
const password = () => screen.getByLabelText<HTMLInputElement>("Password");

async function signUp() {
  render(<SignUpPage />);
  await userEvent.type(phoneNumber(), "01012345678");
  await userEvent.type(nationalId(), "29901011234567");
  await userEvent.type(password(), "abcdefgh");
  await userEvent.click(screen.getByRole("button", { name: "Open wallet" }));
}

const describedBy = (input: HTMLElement) => document.getElementById(input.getAttribute("aria-describedby") ?? "")?.textContent;

test("T009-AC-01: every invalid field has its own message, and the first one gets the focus", async () => {
  fakeApi({
    "POST /api/customers": problem(400, "invalid_input", {
      errors: { phoneNumber: ["Wrong number."], nationalId: ["Wrong ID."], password: ["Too short."] },
    }),
  });

  await signUp();

  await waitFor(() => expect(describedBy(phoneNumber())).toBe("Wrong number."));
  expect(describedBy(nationalId())).toBe("Wrong ID.");
  expect(describedBy(password())).toBe("Too short.");
  expect(phoneNumber().getAttribute("aria-invalid")).toBe("true");
  expect(document.activeElement).toBe(phoneNumber());
  expect(phoneNumber().value).toBe("01012345678");
  expect(router.push).not.toHaveBeenCalled();
});

test("T009-AC-01: only the wrong field is marked", async () => {
  fakeApi({ "POST /api/customers": problem(400, "invalid_input", { errors: { password: ["Too short."] } }) });

  await signUp();

  await waitFor(() => expect(describedBy(password())).toBe("Too short."));
  expect(phoneNumber().getAttribute("aria-invalid")).toBe("false");
  expect(document.activeElement).toBe(password());
});

test.each([
  ["phone_number_used", phoneNumber, "This phone number already has a wallet. Log in instead."],
  ["national_id_used", nationalId, "This national ID number already has a wallet."],
])("T009-AC-01: %s is shown at its field", async (code, field, message) => {
  fakeApi({ "POST /api/customers": problem(409, code) });

  await signUp();

  await waitFor(() => expect(describedBy(field())).toBe(message));
});

test("T009-AC-02: after a sign-up the login page opens", async () => {
  const calls = fakeApi({ "POST /api/customers": { status: 200, body: { phoneNumber: "01012345678" } } });

  await signUp();

  await waitFor(() => expect(router.push).toHaveBeenCalledWith("/login?account=ready"));
  expect(calls).toEqual([
    {
      request: "POST /api/customers",
      body: { phoneNumber: "01012345678", nationalId: "29901011234567", password: "abcdefgh" },
    },
  ]);
});

test("when the wallet can't be reached, the page says so and the form can be sent again", async () => {
  fakeApi({});

  await signUp();

  expect((await screen.findByRole("alert")).textContent).toBe("The wallet can't be reached. Try again in a minute.");
  expect(screen.getByRole<HTMLButtonElement>("button", { name: "Open wallet" }).disabled).toBe(false);
});
