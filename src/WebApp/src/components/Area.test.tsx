import { fireEvent, render, screen, waitFor } from "@testing-library/react";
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

const comeBack = {
  "to the window": () => fireEvent(window, new Event("focus")),
  "to the tab": () => fireEvent(document, new Event("visibilitychange")),
};

async function typeInArea() {
  render(
    <Area role="Customer">
      <input aria-label="Typed" />
    </Area>,
  );
  await userEvent.type(await screen.findByLabelText("Typed"), "50");
}
const typed = () => screen.queryByLabelText<HTMLInputElement>("Typed")?.value;

test.each(["to the window", "to the tab"] as const)(
  "TDR-013: coming back %s after someone else logged in starts the area again with the new customer",
  async (where) => {
    const other = loggedInAs("01298765432", "Customer");
    fakeApi({ "GET /api/me": [loggedInAs("01012345678", "Customer"), other] });
    await typeInArea();

    comeBack[where]();

    expect(await screen.findByText("01298765432")).toBeDefined();
    expect(screen.queryByText("01012345678")).toBeNull();
    expect(typed()).toBe("");
  },
);

test("TDR-013: coming back after someone with another role logged in leads to their own area", async () => {
  fakeApi({ "GET /api/me": [loggedInAs("01012345678", "Customer"), loggedInAs("Cairo-1", "Branch")] });
  await typeInArea();

  comeBack["to the window"]();

  await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/branch"));
  expect(typed()).toBeUndefined();
});

test("TDR-013: coming back after a logout leads to the login page", async () => {
  fakeApi({ "GET /api/me": [loggedInAs("01012345678", "Customer"), problem(401, "unauthorized")] });
  await typeInArea();

  comeBack["to the window"]();

  await waitFor(() => expect(router.replace).toHaveBeenCalledWith("/login"));
});

test.each([
  ["the same customer", loggedInAs("01012345678", "Customer")],
  ["a wallet that can't be reached", { status: 504 }],
])("coming back with %s changes nothing", async (_, answer) => {
  const calls = fakeApi({ "GET /api/me": [loggedInAs("01012345678", "Customer"), answer] });
  await typeInArea();

  comeBack["to the window"]();

  await waitFor(() => expect(calls).toHaveLength(2));
  await new Promise((resolve) => setImmediate(resolve));
  expect(typed()).toBe("50");
  expect(screen.getByText("01012345678")).toBeDefined();
  expect(router.replace).not.toHaveBeenCalled();
});
