import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, test } from "vitest";
import { fakeApi, loggedInAs, problem } from "@/testing/fakeApi";
import { router } from "@/testing/router";
import StaffLoginPage from "./page";

async function logIn() {
  render(<StaffLoginPage />);
  await userEvent.type(screen.getByLabelText("Branch code or user name"), "Cairo-1");
  await userEvent.type(screen.getByLabelText("Password"), "abcdefgh");
  await userEvent.click(screen.getByRole("button", { name: "Log in" }));
}

test.each([
  ["Branch", "/branch"],
  ["Admin", "/admin"],
])("T009-AC-04: the role %s lands in %s", async (role, area) => {
  const calls = fakeApi({ "POST /api/staff/login": { status: 204 }, "GET /api/me": loggedInAs("Cairo-1", role) });

  await logIn();

  await waitFor(() => expect(router.replace).toHaveBeenCalledWith(area));
  expect(calls[0]).toEqual({ request: "POST /api/staff/login", body: { userName: "Cairo-1", password: "abcdefgh" } });
});

test.each([
  ["wrong_credentials", "These login details are wrong. Check them and try again."],
  ["account_locked", "Too many wrong passwords. Try again later."],
  ["branch_disabled", "This branch is disabled. Contact the admin."],
])("T009-AC-03: %s shows an error and stays on the page", async (code, message) => {
  fakeApi({ "POST /api/staff/login": problem(401, code) });

  await logIn();

  expect((await screen.findByRole("alert")).textContent).toBe(message);
  expect(router.replace).not.toHaveBeenCalled();
});
