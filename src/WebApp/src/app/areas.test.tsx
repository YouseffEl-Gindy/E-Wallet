import { render, screen, waitFor } from "@testing-library/react";
import { expect, test } from "vitest";
import { fakeApi, loggedInAs } from "@/testing/fakeApi";
import { router } from "@/testing/router";
import AdminLayout from "./admin/layout";
import BranchLayout from "./branch/layout";
import CustomerLayout from "./customer/layout";

const areas = [
  { address: "/customer", role: "Customer", Layout: CustomerLayout },
  { address: "/branch", role: "Branch", Layout: BranchLayout },
  { address: "/admin", role: "Admin", Layout: AdminLayout },
];

test.each(areas)("T009-AC-04: $address shows its content to the role $role", async ({ role, Layout }) => {
  fakeApi({ "GET /api/me": loggedInAs("someone", role) });

  render(<Layout>The content</Layout>);

  expect(await screen.findByText("The content")).toBeDefined();
  expect(router.replace).not.toHaveBeenCalled();
});

test.each(
  areas.flatMap(({ address, Layout }) =>
    areas.filter((other) => other.address !== address).map((other) => ({ address, Layout, role: other.role, own: other.address })),
  ),
)("T009-AC-05: $address doesn't show its content to the role $role, and sends it to $own", async ({ Layout, role, own }) => {
  fakeApi({ "GET /api/me": loggedInAs("someone", role) });

  render(<Layout>The content</Layout>);

  await waitFor(() => expect(router.replace).toHaveBeenCalledWith(own));
  expect(screen.queryByText("The content")).toBeNull();
});
