import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, test } from "vitest";
import type { Role } from "@/lib/session";
import { fakeApi, loggedInAs, problem } from "@/testing/fakeApi";
import { router } from "@/testing/router";
import { Area } from "./Area";

const open = (role: Role) => render(<Area role={role}>The content</Area>);

test.each<[Role, string]>([
  ["Customer", "01012345678"],
  ["Branch", "Cairo-1"],
  ["Admin", "admin"],
])("T009-AC-04: the role %s sees its own area, with its name", async (role, userName) => {
  fakeApi({ "GET /api/me": loggedInAs(userName, role) });

  open(role);

  expect(await screen.findByText("The content")).toBeDefined();
  expect(screen.getByText(userName)).toBeDefined();
  expect(router.replace).not.toHaveBeenCalled();
});

test.each<[Role, Role, string]>([
  ["Customer", "Branch", "/customer"],
  ["Customer", "Admin", "/customer"],
  ["Branch", "Customer", "/branch"],
  ["Branch", "Admin", "/branch"],
  ["Admin", "Customer", "/admin"],
  ["Admin", "Branch", "/admin"],
])("T009-AC-05: the role %s doesn't see the area of %s, and is sent to %s", async (role, area, own) => {
  fakeApi({ "GET /api/me": loggedInAs("someone", role) });

  open(area);
  expect(screen.queryByText("The content")).toBeNull();

  await waitFor(() => expect(router.replace).toHaveBeenCalledWith(own));
  expect(screen.queryByText("The content")).toBeNull();
});

test.each<[Role, string]>([
  ["Customer", "/login"],
  ["Branch", "/staff/login"],
  ["Admin", "/staff/login"],
])("T009-AC-05: without a login, the area of %s sends to %s", async (area, login) => {
  fakeApi({ "GET /api/me": problem(401, "unauthorized") });

  open(area);

  await waitFor(() => expect(router.replace).toHaveBeenCalledWith(login));
  expect(screen.queryByText("The content")).toBeNull();
});

test("when the wallet can't be reached, the area says so, and it opens after trying again", async () => {
  fakeApi({ "GET /api/me": [problem(500, "internal_server_error"), loggedInAs("01012345678", "Customer")] });
  open("Customer");
  expect((await screen.findByRole("alert")).textContent).toBe("Something went wrong. Try again.");
  expect(router.replace).not.toHaveBeenCalled();

  await userEvent.click(screen.getByRole("button", { name: "Try again" }));

  expect(await screen.findByText("The content")).toBeDefined();
  expect(screen.queryByRole("alert")).toBeNull();
});

test.each<[Role, { status: number; body?: unknown }, string]>([
  ["Customer", { status: 204 }, "/login"],
  ["Branch", { status: 204 }, "/staff/login"],
  ["Customer", problem(401, "unauthorized"), "/login"],
])("How 4: a logout of %s opens the login page, also when the session had already ended", async (role, answer, login) => {
  const calls = fakeApi({ "GET /api/me": loggedInAs("someone", role), "POST /api/logout": answer });
  open(role);

  await userEvent.click(await screen.findByRole("button", { name: "Log out" }));

  await waitFor(() => expect(router.replace).toHaveBeenCalledWith(login));
  expect(calls.at(-1)?.request).toBe("POST /api/logout");
});

test("a logout says that it waits for the wallet", async () => {
  fakeApi({ "GET /api/me": loggedInAs("01012345678", "Customer"), "POST /api/logout": new Promise<never>(() => {}) });
  open("Customer");

  await userEvent.click(await screen.findByRole("button", { name: "Log out" }));

  expect(await screen.findByText("Connecting to the wallet. This can take up to a minute.")).toBeDefined();
});

test("a logout that fails says so, and the customer stays in the area", async () => {
  fakeApi({ "GET /api/me": loggedInAs("01012345678", "Customer"), "POST /api/logout": problem(500, "internal_server_error") });
  open("Customer");

  await userEvent.click(await screen.findByRole("button", { name: "Log out" }));

  expect((await screen.findByRole("alert")).textContent).toBe("You are still logged in. Try again.");
  expect(router.replace).not.toHaveBeenCalled();
});
